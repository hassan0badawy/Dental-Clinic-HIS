using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.DTOs;

public sealed class UpdateDoctorSelfProfileRequest
{
    [Required(ErrorMessage = "Specialty is required.")]
    [MaxLength(100, ErrorMessage = "Specialty cannot exceed 100 characters.")]
    public string Specialty { get; set; } = string.Empty;

    [MaxLength(1000, ErrorMessage = "Bio cannot exceed 1000 characters.")]
    public string? Bio { get; set; }
}
