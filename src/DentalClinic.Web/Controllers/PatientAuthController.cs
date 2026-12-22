using System.Security.Claims;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Route("api/patient-auth")]
public sealed class PatientAuthController : ControllerBase
{
    private readonly IPatientPortalService _patients;

    public PatientAuthController(IPatientPortalService patients)
    {
        _patients = patients;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting("PatientPortalAuth")]
    public async Task<IActionResult> Login(
        [FromBody] PatientPortalSignInRequest request,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Website))
        {
            return BadRequest(new { message = "Unable to process the request.", errors = new { } });
        }

        var patient = await _patients.FindMatchingPatientAsync(
            request.Email, request.Phone, cancellationToken);
        if (patient is null)
        {
            return Unauthorized(new
            {
                message = "Email or phone number is incorrect. Check them, or create an account.",
                errors = new { }
            });
        }

        await SignInPatientAsync(patient);
        return Ok(new
        {
            message = "Sign-in successful.",
            user = new
            {
                patient.PatientId,
                patient.FullName,
                patient.Email,
                role = Role.Patient.ToString()
            }
        });
    }

    [AllowAnonymous]
    [HttpPost("register")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5 * 1024 * 1024)]
    [EnableRateLimiting("PatientPortalAuth")]
    public async Task<IActionResult> Register(
        [FromForm] PatientPortalSignUpRequest request,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Website))
        {
            return BadRequest(new { message = "Unable to process the request.", errors = new { } });
        }

        try
        {
            var patient = await _patients.RegisterAsync(request, cancellationToken);
            await SignInPatientAsync(patient);
            return Created("/api/patient-portal/me", new
            {
                message = "Account created.",
                user = new
                {
                    patient.PatientId,
                    patient.FullName,
                    patient.Email,
                    role = Role.Patient.ToString()
                }
            });
        }
        catch (PatientValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
        catch (Exception exception) when (exception is PatientEmailConflictException or PatientPhoneConflictException)
        {
            return Conflict(new
            {
                message = "Unable to create an account with those details.",
                errors = new { }
            });
        }
    }

    private Task SignInPatientAsync(Patient patient)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.Name, patient.FullName),
            new Claim(ClaimTypes.Email, patient.Email ?? string.Empty),
            new Claim(ClaimTypes.Role, Role.Patient.ToString()),
            new Claim("PatientId", patient.PatientId.ToString())
        };
        var identity = new ClaimsIdentity(claims, "CookieAuth");
        return HttpContext.SignInAsync(
            "CookieAuth",
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });
    }
}
