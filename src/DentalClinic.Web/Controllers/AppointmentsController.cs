using System.Security.Claims;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Authorize(Roles = "Doctor,Staff")]
[Route("api/appointments")]
public sealed class AppointmentsController : ControllerBase
{
    private const int FixedDurationMinutes = 30;
    private readonly AppointmentService _appointments;

    public AppointmentsController(AppointmentService appointments)
    {
        _appointments = appointments;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? doctorId, [FromQuery] int? patientId,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] AppointmentStatus? status,
        [FromQuery] string? view = null, [FromQuery] string? date = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
    {
        if (User.IsInRole("Doctor"))
        {
            var myDoctorId = await CurrentDoctorIdAsync(ct);
            if (myDoctorId is null) return StatusCode(403, new { message = "No doctor profile is linked to this account." });
            doctorId = myDoctorId;
        }
        DateOnly? parsedDate = null;
        if (!string.IsNullOrWhiteSpace(date))
        {
            if (!DateOnly.TryParseExact(date.Trim(), "yyyy-MM-dd", out var d))
                return BadRequest(new { message = "Please provide a valid date (yyyy-MM-dd)." });
            parsedDate = d;
        }
        var result = await _appointments.GetAsync(doctorId, patientId, from, to, status, page, pageSize, ct, view, parsedDate);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var result = await _appointments.GetByIdAsync(id, ct);
        if (result is null) return NotFound(new { message = "Appointment not found." });
        var denied = await EnsureDoctorAccessAsync(result, ct);
        return denied ?? Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "Staff")]
    public async Task<IActionResult> Book([FromBody] BookAppointmentRequest request, CancellationToken ct)
    {
        if (request.DurationMinutes.HasValue && request.DurationMinutes.Value != FixedDurationMinutes)
            return InvalidFixedDuration();
        request.DurationMinutes = FixedDurationMinutes;
        try
        {
            var result = await _appointments.BookAsync(request, ct);
            return CreatedAtAction(nameof(GetById), new { id = result.AppointmentId }, result);
        }
        catch (AppointmentValidationException ex) { return BadRequest(new { message = ex.Message, errors = ex.Errors }); }
        catch (AppointmentConflictException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPut("{id:int}/reschedule")]
    [Authorize(Roles = "Staff")]
    public async Task<IActionResult> Reschedule(int id, [FromBody] RescheduleRequest request, CancellationToken ct)
    {
        var existing = await _appointments.GetByIdAsync(id, ct);
        if (existing is null) return NotFound(new { message = "Appointment not found." });
        var denied = await EnsureDoctorAccessAsync(existing, ct);
        if (denied is not null) return denied;
        if (request.DurationMinutes.HasValue && request.DurationMinutes.Value != FixedDurationMinutes)
            return InvalidFixedDuration();
        request.DurationMinutes = FixedDurationMinutes;
        try
        {
            var result = await _appointments.RescheduleAsync(id, request, ct);
            return result is null ? NotFound(new { message = "Appointment not found." }) : Ok(result);
        }
        catch (AppointmentValidationException ex) { return BadRequest(new { message = ex.Message, errors = ex.Errors }); }
        catch (AppointmentConflictException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = "Staff")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var existing = await _appointments.GetByIdAsync(id, ct);
        if (existing is null) return NotFound(new { message = "Appointment not found." });
        var denied = await EnsureDoctorAccessAsync(existing, ct);
        if (denied is not null) return denied;
        try
        {
            var result = await _appointments.CancelAsync(id, ct);
            return result is null ? NotFound(new { message = "Appointment not found." }) : Ok(result);
        }
        catch (AppointmentConflictException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "Doctor,Staff")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateAppointmentStatusRequest request, CancellationToken ct)
    {
        var existing = await _appointments.GetByIdAsync(id, ct);
        if (existing is null) return NotFound(new { message = "Appointment not found." });
        var denied = await EnsureDoctorAccessAsync(existing, ct);
        if (denied is not null) return denied;
        try
        {
            var result = await _appointments.UpdateStatusAsync(id, request, ct);
            return result is null ? NotFound(new { message = "Appointment not found." }) : Ok(result);
        }
        catch (AppointmentConflictException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("{id:int}/resync")]
    [Authorize(Roles = "Doctor,Staff")]
    public async Task<IActionResult> Resync(int id, CancellationToken ct)
    {
        var existing = await _appointments.GetByIdAsync(id, ct);
        if (existing is null) return NotFound(new { message = "Appointment not found." });
        var denied = await EnsureDoctorAccessAsync(existing, ct);
        if (denied is not null) return denied;
        try
        {
            var result = await _appointments.ReSyncAsync(id, ct);
            return result is null ? NotFound(new { message = "Appointment not found." }) : Ok(result);
        }
        catch (AppointmentValidationException ex) { return BadRequest(new { message = ex.Message, errors = ex.Errors }); }
    }

    [HttpGet("/api/doctors/{doctorId:int}/availability")]
    public async Task<IActionResult> Availability(
        int doctorId,
        [FromQuery] string? date,
        [FromQuery] int? durationMinutes,
        CancellationToken ct)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", out var parsed))
            return BadRequest(new { message = "Please provide a valid date.", errors = new Dictionary<string, string[]> { ["date"] = ["Date must use yyyy-MM-dd."] } });
        if (durationMinutes.HasValue && durationMinutes.Value != FixedDurationMinutes)
            return InvalidFixedDuration();
        durationMinutes = FixedDurationMinutes;
        try
        {
            var slots = await _appointments.GetAvailabilityAsync(doctorId, parsed, durationMinutes, ct);
            return Ok(slots);
        }
        catch (AppointmentValidationException ex) { return BadRequest(new { message = ex.Message, errors = ex.Errors }); }
    }

    private static IActionResult InvalidFixedDuration() => new BadRequestObjectResult(new
    {
        message = "Please correct the submitted fields.",
        errors = new Dictionary<string, string[]>
        {
            ["DurationMinutes"] = [$"Appointment duration is fixed at {FixedDurationMinutes} minutes."]
        }
    });

    private async Task<int?> CurrentDoctorIdAsync(CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return null;
        return await _appointments.GetDoctorIdForUserAsync(userId, ct);
    }

    private async Task<IActionResult?> EnsureDoctorAccessAsync(AppointmentResponse appointment, CancellationToken ct)
    {
        if (!User.IsInRole("Doctor")) return null;
        var myDoctorId = await CurrentDoctorIdAsync(ct);
        if (myDoctorId is null) return StatusCode(403, new { message = "No doctor profile is linked to this account." });
        return appointment.DoctorId == myDoctorId.Value
            ? null
            : StatusCode(403, new { message = "Doctors can only access their own appointments." });
    }
}
