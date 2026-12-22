using System.Security.Claims;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Authorize(Policy = "PatientOnly")]
[Route("api/patient-portal")]
public sealed class PatientPortalController : ControllerBase
{
    private readonly IPatientPortalService _portal;

    public PatientPortalController(IPatientPortalService portal)
    {
        _portal = portal;
    }

    [HttpGet("me")]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        if (!TryGetPatientId(out var patientId)) return InvalidSession();
        var profile = await _portal.GetProfileAsync(patientId, cancellationToken);
        return profile is null ? NotFound(new { message = "Patient profile not found." }) : Ok(profile);
    }

    [HttpPut("me")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5 * 1024 * 1024)]
    public async Task<IActionResult> UpdateProfile(
        [FromForm] PatientPortalProfileUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetPatientId(out var patientId)) return InvalidSession();

        try
        {
            var profile = await _portal.UpdateProfileAsync(patientId, request, cancellationToken);
            if (profile is null)
            {
                return NotFound(new { message = "Patient profile not found." });
            }

            await RefreshPatientCookieAsync(profile);
            return Ok(profile);
        }
        catch (PatientValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
        catch (PatientEmailConflictException)
        {
            return Conflict(new
            {
                message = "Unable to update your profile with those details.",
                errors = new { }
            });
        }
    }

    [HttpGet("visits")]
    public async Task<IActionResult> GetVisits(CancellationToken cancellationToken)
    {
        if (!TryGetPatientId(out var patientId)) return InvalidSession();
        var visits = await _portal.GetVisitsAsync(patientId, cancellationToken);
        return visits is null
            ? NotFound(new { message = "Patient profile not found." })
            : Ok(visits);
    }

    [HttpGet("files")]
    public async Task<IActionResult> GetFiles(CancellationToken cancellationToken)
    {
        if (!TryGetPatientId(out var patientId)) return InvalidSession();
        var files = await _portal.GetFilesAsync(patientId, cancellationToken);
        return files is null
            ? NotFound(new { message = "Patient profile not found." })
            : Ok(files);
    }

    [HttpGet("files/{fileId:int}/download")]
    public async Task<IActionResult> DownloadFile(
        int fileId,
        [FromQuery] bool inline,
        CancellationToken cancellationToken)
    {
        if (!TryGetPatientId(out var patientId)) return InvalidSession();
        var file = await _portal.OpenFileAsync(patientId, fileId, cancellationToken);
        if (file is null) return NotFound(new { message = "File not found." });

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";
        if (inline)
        {
            Response.Headers["Content-Security-Policy"] = "sandbox";
            return File(file.Content, file.ContentType, enableRangeProcessing: true);
        }

        return File(file.Content, file.ContentType, file.FileName, enableRangeProcessing: true);
    }

    [HttpGet("doctors")]
    public async Task<IActionResult> GetDoctors(CancellationToken cancellationToken) =>
        Ok(await _portal.GetDoctorsAsync(cancellationToken));

    [HttpGet("doctors/{doctorId:int}/availability")]
    public async Task<IActionResult> GetAvailability(
        int doctorId,
        [FromQuery] string? date,
        [FromQuery] int? durationMinutes,
        CancellationToken cancellationToken)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", out var parsed))
        {
            return BadRequest(new
            {
                message = "Please provide a valid date.",
                errors = new Dictionary<string, string[]> { ["date"] = ["Date must use yyyy-MM-dd."] }
            });
        }

        try
        {
            var slots = await _portal.GetAvailabilityAsync(
                doctorId, parsed, durationMinutes, cancellationToken);
            return Ok(slots);
        }
        catch (AppointmentValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
    }

    [HttpGet("appointments")]
    public async Task<IActionResult> GetAppointments(CancellationToken cancellationToken)
    {
        if (!TryGetPatientId(out var patientId)) return InvalidSession();
        return Ok(await _portal.GetAppointmentsAsync(patientId, cancellationToken));
    }

    [HttpGet("appointments/{appointmentId:int}")]
    public async Task<IActionResult> GetAppointment(int appointmentId, CancellationToken cancellationToken)
    {
        if (!TryGetPatientId(out var patientId)) return InvalidSession();
        var appointment = await _portal.GetAppointmentAsync(patientId, appointmentId, cancellationToken);
        return appointment is null ? NotFound(new { message = "Appointment not found." }) : Ok(appointment);
    }

    [HttpPost("appointments")]
    public async Task<IActionResult> Book(
        [FromBody] PatientPortalBookAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetPatientId(out var patientId)) return InvalidSession();
        try
        {
            var appointment = await _portal.BookAsync(patientId, request, cancellationToken);
            return CreatedAtAction(nameof(GetAppointment),
                new { appointmentId = appointment.AppointmentId }, appointment);
        }
        catch (AppointmentValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
        catch (AppointmentConflictException exception)
        {
            return Conflict(ConflictEnvelope(exception.Message));
        }
    }

    [HttpPut("appointments/{appointmentId:int}/reschedule")]
    public async Task<IActionResult> Reschedule(
        int appointmentId,
        [FromBody] PatientPortalRescheduleRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetPatientId(out var patientId)) return InvalidSession();
        try
        {
            var appointment = await _portal.RescheduleAsync(
                patientId, appointmentId, request, cancellationToken);
            return appointment is null
                ? NotFound(new { message = "Appointment not found." })
                : Ok(appointment);
        }
        catch (AppointmentValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
        catch (AppointmentConflictException exception)
        {
            return Conflict(ConflictEnvelope(exception.Message));
        }
    }

    [HttpPost("appointments/{appointmentId:int}/cancel")]
    public async Task<IActionResult> Cancel(int appointmentId, CancellationToken cancellationToken)
    {
        if (!TryGetPatientId(out var patientId)) return InvalidSession();
        try
        {
            var appointment = await _portal.CancelAsync(patientId, appointmentId, cancellationToken);
            return appointment is null
                ? NotFound(new { message = "Appointment not found." })
                : Ok(appointment);
        }
        catch (AppointmentConflictException exception)
        {
            return Conflict(ConflictEnvelope(exception.Message));
        }
    }

    private bool TryGetPatientId(out int patientId) =>
        int.TryParse(User.FindFirst("PatientId")?.Value, out patientId);

    private Task RefreshPatientCookieAsync(PatientResponse profile)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.Name, profile.FullName),
            new Claim(ClaimTypes.Email, profile.Email ?? string.Empty),
            new Claim(ClaimTypes.Role, Role.Patient.ToString()),
            new Claim("PatientId", profile.PatientId.ToString())
        };
        var identity = new ClaimsIdentity(claims, "CookieAuth");
        return HttpContext.SignInAsync(
            "CookieAuth",
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });
    }

    private UnauthorizedObjectResult InvalidSession() =>
        Unauthorized(new { message = "Invalid patient session." });

    private static object ConflictEnvelope(string message) =>
        new { message, errors = new Dictionary<string, string[]>() };
}
