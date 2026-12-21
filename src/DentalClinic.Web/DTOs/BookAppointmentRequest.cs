using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.DTOs;

public sealed class BookAppointmentRequest
{
    [Range(1, int.MaxValue)]
    public int PatientId { get; set; }

    [Range(1, int.MaxValue)]
    public int DoctorId { get; set; }

    public DateTime StartTime { get; set; }

    [Range(15, 120)]
    public int? DurationMinutes { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }
}
