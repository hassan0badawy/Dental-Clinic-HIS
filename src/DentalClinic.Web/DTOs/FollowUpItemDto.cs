namespace DentalClinic.Web.DTOs;

public sealed record FollowUpItemDto(
    int VisitId,
    int? SourceAppointmentId,
    int PatientId,
    string PatientName,
    string PatientPhone,
    int DoctorId,
    string DoctorName,
    DateOnly FollowUpDate,
    string? FollowUpNotes);
