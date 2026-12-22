// OWNER: P3 - (Phase 2) Visit APIs

using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace DentalClinic.Web.Controllers;

// Thin controller: validates the HTTP side (roles, routes) and delegates everything else to VisitService.
[ApiController]
[Authorize(Roles = "Admin,Doctor,Staff")]   // Reading: everyone except patients
public class VisitsController : ControllerBase
{
    private readonly VisitService _visitService;
    private readonly DoctorPatientAccessService _access;

    public VisitsController(VisitService visitService, DoctorPatientAccessService access)
    {
        _visitService = visitService;
        _access = access;
    }

    // The Doctor record of the signed-in account (null when the user is not a doctor)
    private async Task<int?> CurrentDoctorIdAsync(CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return null;
        return await _visitService.GetDoctorIdForUserAsync(userId, ct);
    }

    // GET /api/visits/my-doctor  -> { doctorId } so the visit form can lock the doctor field to the signed-in doctor
    [HttpGet("api/visits/my-doctor")]
    [Authorize(Roles = "Doctor")]
    public async Task<IActionResult> GetMyDoctor(CancellationToken ct)
    {
        var doctorId = await CurrentDoctorIdAsync(ct);
        return doctorId is null
            ? NotFound(new { message = "No doctor profile is linked to this account." })
            : Ok(new { doctorId });
    }

    // GET /api/patients/5/visits  -> the patient's visit history
    [HttpGet("api/patients/{patientId:int}/visits")]
    public async Task<IActionResult> GetByPatient(int patientId, CancellationToken ct)
    {
        if (!await _access.CanAccessPatientAsync(User, patientId, ct)) return Forbid();
        var visits = await _visitService.GetByPatientAsync(patientId, ct);
        if (visits is not null && User.IsInRole("Doctor"))
        {
            var doctorId = await _access.GetDoctorIdAsync(User, ct);
            visits = visits.Where(v => v.DoctorId == doctorId).ToList();
        }
        return visits is null ? NotFound(new { message = "Patient not found." }) : Ok(visits);
    }

    // GET /api/visits/mine  -> the signed-in doctor's own page data (doctor info + their visits)
    [HttpGet("api/visits/mine")]
    [Authorize(Roles = "Doctor")]
    public async Task<IActionResult> GetMine(CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        var home = await _visitService.GetDoctorHomeAsync(userId, ct);
        return home is null
            ? NotFound(new { message = "No doctor profile is linked to this account." })
            : Ok(home);
    }

    // GET /api/visits/7
    [HttpGet("api/visits/{id:int}")]
    public async Task<ActionResult<VisitResponse>> GetById(int id, CancellationToken ct)
    {
        var visit = await _visitService.GetByIdAsync(id, ct);
        if (visit is not null && User.IsInRole("Doctor") &&
            visit.DoctorId != await _access.GetDoctorIdAsync(User, ct)) return Forbid();
        return visit is null ? NotFound(new { message = "Visit not found." }) : Ok(visit);
    }

    // POST /api/visits  -> writing is limited to Doctor and Admin
    [HttpPost("api/visits")]
    [Authorize(Roles = "Admin,Doctor")]
    public async Task<IActionResult> Create([FromBody] CreateVisitRequest request, CancellationToken ct)
    {
        // A doctor always records a visit under their own name; only an admin may choose another doctor.
        if (User.IsInRole("Doctor"))
        {
            var myDoctorId = await CurrentDoctorIdAsync(ct);
            if (myDoctorId is null)
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "No doctor profile is linked to this account." });
            if (!await _access.CanAccessPatientAsync(User, request.PatientId, ct))
                return Forbid();
            if (request.AppointmentId is null && !await _access.HasPriorVisitAsync(request.PatientId, myDoctorId.Value, ct))
                return Forbid();
            request.DoctorId = myDoctorId.Value;
        }

        try
        {
            var visit = await _visitService.CreateAsync(request, ct);
            return CreatedAtAction(nameof(GetById), new { id = visit.VisitId }, visit);
        }
        catch (VisitValidationException ex)
        {
            return BadRequest(new { message = ex.Message, errors = ex.Errors });
        }
    }

    // PUT /api/visits/7
    [HttpPut("api/visits/{id:int}")]
    [Authorize(Roles = "Admin,Doctor")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateVisitRequest request, CancellationToken ct)
    {
        if (User.IsInRole("Doctor"))
        {
            var denied = await EnsureOwnVisitAsync(id, ct);
            if (denied is not null) return denied;
            request.DoctorId = (await CurrentDoctorIdAsync(ct))!.Value;
        }

        try
        {
            var visit = await _visitService.UpdateAsync(id, request, ct);
            return visit is null ? NotFound(new { message = "Visit not found." }) : Ok(visit);
        }
        catch (VisitValidationException ex)
        {
            return BadRequest(new { message = ex.Message, errors = ex.Errors });
        }
        catch (VisitLockedException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    // POST /api/visits/7/amend  -> creates a NEW version of a completed/cancelled visit (the old one stays as it was)
    [HttpPost("api/visits/{id:int}/amend")]
    [Authorize(Roles = "Admin,Doctor")]
    public async Task<IActionResult> Amend(int id, [FromBody] AmendVisitRequest request, CancellationToken ct)
    {
        if (User.IsInRole("Doctor"))
        {
            var denied = await EnsureOwnVisitAsync(id, ct);
            if (denied is not null) return denied;
            request.DoctorId = (await CurrentDoctorIdAsync(ct))!.Value;
        }

        try
        {
            var visit = await _visitService.AmendAsync(id, request, ct);
            return visit is null
                ? NotFound(new { message = "Visit not found." })
                : CreatedAtAction(nameof(GetById), new { id = visit.VisitId }, visit);
        }
        catch (VisitValidationException ex)
        {
            return BadRequest(new { message = ex.Message, errors = ex.Errors });
        }
        catch (VisitLockedException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    // PATCH /api/visits/7/status   body: { "status": "Completed" }
    [HttpPatch("api/visits/{id:int}/status")]
    [Authorize(Roles = "Admin,Doctor")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateVisitStatusRequest request, CancellationToken ct)
    {
        if (User.IsInRole("Doctor"))
        {
            var denied = await EnsureOwnVisitAsync(id, ct);
            if (denied is not null) return denied;
        }

        try
        {
            var visit = await _visitService.UpdateStatusAsync(id, request.Status, ct);
            return visit is null ? NotFound(new { message = "Visit not found." }) : Ok(visit);
        }
        catch (VisitValidationException ex)
        {
            return BadRequest(new { message = ex.Message, errors = ex.Errors });
        }
        catch (VisitLockedException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    // Doctors may change only their own visits. Returns an error result, or null when the visit is theirs.
    private async Task<IActionResult?> EnsureOwnVisitAsync(int visitId, CancellationToken ct)
    {
        var visit = await _visitService.GetByIdAsync(visitId, ct);
        if (visit is null)
            return NotFound(new { message = "Visit not found." });

        var myDoctorId = await CurrentDoctorIdAsync(ct);
        if (myDoctorId is null || visit.DoctorId != myDoctorId.Value)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Only the treating doctor can change this visit." });

        return null;
    }
}
