using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace DentalClinic.Web.DTOs;

/// <summary>Credentials used to sign in to the patient portal.</summary>
public sealed record PatientPortalSignInRequest
{
    [Required, EmailAddress, StringLength(100)]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(20)]
    public string Phone { get; init; } = string.Empty;

    public string? Website { get; init; }
}

/// <summary>Patient profile details submitted when creating a portal account.</summary>
public sealed record PatientPortalSignUpRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string FullName { get; init; } = string.Empty;

    [ValidPatientDateOfBirth]
    public DateOnly DateOfBirth { get; init; }

    [Required, StringLength(20)]
    [RegularExpression(@"^[0-9+() -]+$", ErrorMessage = "Phone may contain only digits, spaces, +, -, ( and ).")]
    public string Phone { get; init; } = string.Empty;

    [Required, StringLength(100), EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(10)]
    public string Gender { get; init; } = string.Empty;

    [StringLength(255)]
    public string? Address { get; init; }

    public IFormFile? Photo { get; init; }

    public string? Website { get; init; }
}

/// <summary>Patient-selected doctor, time, and duration for a new appointment.</summary>
public sealed record PatientPortalBookAppointmentRequest
{
    [Range(1, int.MaxValue)]
    public int DoctorId { get; init; }

    public DateTimeOffset StartTime { get; init; }

    [Range(15, 120)]
    public int? DurationMinutes { get; init; }
}

/// <summary>New time and duration for one of the patient's existing appointments.</summary>
public sealed record PatientPortalRescheduleRequest
{
    public DateTimeOffset StartTime { get; init; }

    [Range(15, 120)]
    public int? DurationMinutes { get; init; }
}

/// <summary>Profile fields a patient can update in their own account.</summary>
public sealed record PatientPortalProfileUpdateRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string FullName { get; init; } = string.Empty;

    [ValidPatientDateOfBirth]
    public DateOnly DateOfBirth { get; init; }

    [Required, StringLength(20)]
    [RegularExpression(@"^[0-9+() -]+$", ErrorMessage = "Phone may contain only digits, spaces, +, -, ( and ).")]
    public string Phone { get; init; } = string.Empty;

    [Required, StringLength(100), EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(10)]
    public string Gender { get; init; } = string.Empty;

    [StringLength(255)]
    public string? Address { get; init; }

    public IFormFile? Photo { get; init; }

    public bool RemovePhoto { get; init; }
}
