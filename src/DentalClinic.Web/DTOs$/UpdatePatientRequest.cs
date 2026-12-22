// OWNER: P4 - data el ta3deel + sora gdeeda optional

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace DentalClinic.Web.DTOs;

public class UpdatePatientRequest
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [ValidPatientDateOfBirth]
    public DateOnly DateOfBirth { get; set; }

    [Required]
    [StringLength(20)]
    [RegularExpression(@"^[0-9+() -]+$", ErrorMessage = "Phone may contain only digits, spaces, +, -, ( and ).")]
    public string Phone { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [StringLength(10)]
    public string? Gender { get; set; }

    [StringLength(255)]
    public string? Address { get; set; }

    public IFormFile? Photo { get; set; }

    public bool RemovePhoto { get; set; }
}
