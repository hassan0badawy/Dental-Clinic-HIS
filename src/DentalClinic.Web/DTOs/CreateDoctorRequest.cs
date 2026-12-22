using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.DTOs;

public sealed class CreateDoctorRequest
{
    [Required(ErrorMessage = "Full name is required.")]
    [MaxLength(100, ErrorMessage = "Full name cannot exceed 100 characters.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email format.")]
    [MaxLength(100, ErrorMessage = "Email cannot exceed 100 characters.")]
    public string Email { get; set; } = string.Empty;

    [MaxLength(20, ErrorMessage = "Phone cannot exceed 20 characters.")]
    [ValidEgyptianPhone]
    public string? Phone { get; set; }

    [MaxLength(255, ErrorMessage = "Address cannot exceed 255 characters.")]
    public string? Address { get; set; }

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
    [MaxLength(100, ErrorMessage = "Password cannot exceed 100 characters.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Specialty is required.")]
    [MaxLength(100, ErrorMessage = "Specialty cannot exceed 100 characters.")]
    public string Specialty { get; set; } = string.Empty;

    [MaxLength(1000, ErrorMessage = "Bio cannot exceed 1000 characters.")]
    public string? Bio { get; set; }

    [MaxLength(255, ErrorMessage = "CalendarId cannot exceed 255 characters.")]
    public string? CalendarId { get; set; }
}
