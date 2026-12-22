// OWNER: P2 - login / logout / me (+ register Phase 2)

using System.Security.Claims;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly IPatientPortalService _patientPortal;

    public AuthController(AuthService authService, IPatientPortalService patientPortal)
    {
        _authService = authService;
        _patientPortal = patientPortal;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "Please provide a valid email and password." });

        var user = await _authService.ValidateCredentialsAsync(request.Email, request.Password);

        if (user == null)
            return Unauthorized(new { message = "Invalid email or password." });

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        var identity = new ClaimsIdentity(claims, "CookieAuth");
        var principal = new ClaimsPrincipal(identity);

        var authProperties = new AuthenticationProperties
        {
            IsPersistent = false 
        };

        await HttpContext.SignInAsync("CookieAuth", principal, authProperties);

        return Ok(new
        {
            message = "Login successful.",
            user = new
            {
                user.UserId,
                user.FullName,
                user.Email,
                role = user.Role.ToString()
            }
        });
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync("CookieAuth");
        return Ok(new { message = "Logged out successfully." });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        if (User.IsInRole("Patient"))
        {
            var rawPatientId = User.FindFirstValue("PatientId");
            if (!int.TryParse(rawPatientId, out var patientId))
            {
                return Unauthorized(new { message = "Invalid authentication session." });
            }

            var patient = await _patientPortal.GetProfileAsync(patientId, cancellationToken);
            if (patient is null)
            {
                return Unauthorized(new { message = "Patient account not found." });
            }

            return Ok(new
            {
                patientId = patient.PatientId,
                patient.FullName,
                patient.Email,
                patient.Phone,
                role = "Patient"
            });
        }

        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(rawId, out var userId))
        {
            return Unauthorized(new { message = "Invalid authentication session." });
        }

        var profile = await _authService.GetProfileByIdAsync(userId, cancellationToken);
        if (profile is null)
        {
            return Unauthorized(new { message = "User account not found." });
        }

        return Ok(profile);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPut("me")]
    public async Task<IActionResult> UpdateMe(
        [FromBody] UpdateOwnProfileRequest request,
        CancellationToken cancellationToken)
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(rawId, out var userId))
        {
            return Unauthorized(new { message = "Invalid authentication session." });
        }

        var trimmedName = request.FullName?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            return BadRequest(new
            {
                message = "Please correct the submitted fields.",
                errors = new Dictionary<string, string[]> { ["fullName"] = ["Full name is required."] }
            });
        }

        var updated = await _authService.UpdateOwnProfileAsync(
            userId,
            trimmedName,
            request.Phone,
            request.Address,
            cancellationToken);

        if (updated is null)
        {
            return Unauthorized(new { message = "User account not found." });
        }

        return Ok(updated);
    }
}