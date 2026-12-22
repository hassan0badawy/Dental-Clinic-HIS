using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.DTOs;

/// <summary>Doctor details safe to display in the patient portal.</summary>
public sealed record PatientPortalDoctorResponse(int DoctorId, string FullName, string Specialty);

/// <summary>Appointment details visible to the patient who owns the appointment.</summary>
public sealed record PatientPortalAppointmentResponse(
    int AppointmentId,
    int DoctorId,
    string DoctorName,
    string Specialty,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    AppointmentStatus Status);

/// <summary>Visit details safe for the patient portal; internal staff/amendment identifiers are omitted.</summary>
public sealed record PatientPortalVisitResponse(
    string? DoctorName,
    string VisitType,
    string Status,
    DateTime VisitDate,
    string? Diagnosis,
    string? ClinicalNotes,
    DateOnly? FollowUpDate,
    string? FollowUpNotes,
    IReadOnlyList<PatientPortalProcedureResponse> Procedures);

public sealed record PatientPortalProcedureResponse(string Name, int? ToothNumber, string? Notes, DateTime PerformedAt);

/// <summary>File metadata visible to the owning patient; uploader and patient identifiers are omitted.</summary>
public sealed record PatientPortalFileResponse(
    int FileId,
    string Category,
    string FileName,
    long SizeBytes,
    string? Description,
    DateTime UploadedAt);
