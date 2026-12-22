using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.DTOs;

public sealed class AppointmentResponse
{
    public int AppointmentId { get; init; }
    public int PatientId { get; init; }
    public string PatientName { get; init; } = string.Empty;
    public int DoctorId { get; init; }
    public string DoctorName { get; init; } = string.Empty;
    public string Specialty { get; init; } = string.Empty;
    public DateTime StartTime { get; init; }
    public DateTime EndTime { get; init; }
    public AppointmentStatus Status { get; init; }
    public string? Notes { get; init; }
    public CalendarSyncStatus CalendarSyncStatus { get; init; }
    public string? CalendarSyncError { get; init; }
    public DateTime CreatedAt { get; init; }
    // The visit recorded for this appointment (latest non-cancelled version), if any.
    public int? VisitId { get; set; }
}

public sealed class UpdateAppointmentStatusRequest
{
    public AppointmentStatus Status { get; set; }
}

public sealed class AvailabilitySlotResponse
{
    public DateTime Start { get; init; }
    public DateTime End { get; init; }
}
