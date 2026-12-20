// OWNER: P1 - Doctor profile & management endpoints

using System.Security.Claims;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

/// <summary>
/// Endpoints for viewing doctor profiles, Admin doctor management, and Doctor self-profile updates.
/// </summary>
[ApiController]
[Route("api/doctors")]
public class DoctorsController : ControllerBase
{
    private const string MissingProfileMessage =
        "Doctor profile not found. Please contact an administrator.";

    private readonly DoctorService _doctorService;

    public DoctorsController(DoctorService doctorService)
    {
        _doctorService = doctorService;
    }

    [Authorize(Policy = "ClinicStaff")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DoctorResponse>>> GetAll(
        CancellationToken cancellationToken)
    {
        var includeInactive = User.IsInRole(nameof(Role.Admin));
        var doctors = await _doctorService.GetAllDoctorsAsync(includeInactive, cancellationToken);
        return Ok(doctors);
    }

    [Authorize(Policy = "ClinicStaff")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<DoctorResponse>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var includeInactive = User.IsInRole(nameof(Role.Admin));
        var doctor = await _doctorService.GetDoctorByIdAsync(id, includeInactive, cancellationToken);
        return doctor is null ? NotFound() : Ok(doctor);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpGet("admin")]
    public async Task<ActionResult<IReadOnlyList<AdminDoctorResponse>>> GetAllForAdmin(
        CancellationToken cancellationToken)
    {
        var doctors = await _doctorService.GetAllDoctorsForAdminAsync(cancellationToken);
        return Ok(doctors);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpGet("admin/{id:int}")]
    public async Task<ActionResult<AdminDoctorResponse>> GetByIdForAdmin(
        int id,
        CancellationToken cancellationToken)
    {
        var doctor = await _doctorService.GetDoctorByIdForAdminAsync(id, cancellationToken);
        return doctor is null ? NotFound() : Ok(doctor);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost]
    public async Task<ActionResult<AdminDoctorResponse>> Create(
        [FromBody] CreateDoctorRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await _doctorService.CreateDoctorAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetByIdForAdmin), new { id = created.DoctorId }, created);
        }
        catch (DoctorValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
        catch (DoctorConflictException exception)
        {
            return Conflict(new
            {
                message = exception.Message,
                errors = new Dictionary<string, string[]> { [exception.Field] = [exception.Message] }
            });
        }
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<AdminDoctorResponse>> UpdateByAdmin(
        int id,
        [FromBody] UpdateDoctorByAdminRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _doctorService.UpdateDoctorByAdminAsync(id, request, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (DoctorValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
        catch (DoctorConflictException exception)
        {
            return Conflict(new
            {
                message = exception.Message,
                errors = new Dictionary<string, string[]> { [exception.Field] = [exception.Message] }
            });
        }
    }

    [Authorize(Policy = "DoctorOnly")]
    [HttpGet("me")]
    public async Task<ActionResult<DoctorResponse>> GetMyProfile(CancellationToken cancellationToken)
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(rawId, out var userId))
        {
            return Unauthorized(new { message = "Invalid authentication session." });
        }

        var profile = await _doctorService.GetMyProfileAsync(userId, cancellationToken);
        return profile is null
            ? NotFound(new { message = MissingProfileMessage })
            : Ok(profile);
    }

    [Authorize(Policy = "DoctorOnly")]
    [HttpPut("me")]
    public async Task<ActionResult<DoctorResponse>> UpdateMyProfile(
        [FromBody] UpdateDoctorSelfProfileRequest request,
        CancellationToken cancellationToken)
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(rawId, out var userId))
        {
            return Unauthorized(new { message = "Invalid authentication session." });
        }

        try
        {
            var updated = await _doctorService.UpdateMyProfileAsync(userId, request, cancellationToken);
            return updated is null
                ? NotFound(new { message = MissingProfileMessage })
                : Ok(updated);
        }
        catch (DoctorValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
    }
}
