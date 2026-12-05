using system.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.Models
{

    [Key]
    public int PatientId { get; set; }

    [Required , MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    public DateOnly DateOfBirth { get; set; }

    [MaxLength(100)]
    public string ? Gender { get; set; }

    [Required, MaxLength(20)]
    public string? Phone { get; set; } = string.Empty;

    [MaxLength(100)]
    public string ? Email { get; set; }

    [MaxLength(255)]
    public string? Address { get; set; }

    // path of uploaded image (e.g. /uploads/patients/abc.jpg)
    [MaxLength(255)]
    public string? PhotoPath { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

}