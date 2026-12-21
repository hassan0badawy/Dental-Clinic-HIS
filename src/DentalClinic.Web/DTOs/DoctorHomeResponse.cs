// (Phase 2) Data for the doctor's own home page: who the doctor is + the doctor's visits

using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.DTOs;

public sealed class DoctorHomeResponse
{
    public int DoctorId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string? Specialty { get; init; }
    public IReadOnlyList<DoctorVisitItem> Visits { get; init; } = Array.Empty<DoctorVisitItem>();
}

public sealed class DoctorVisitItem
{
    public int VisitId { get; init; }
    public int PatientId { get; init; }
    public string PatientName { get; init; } = string.Empty;
    public VisitSource VisitSource { get; init; }
    public VisitType VisitType { get; init; }
    public VisitStatus Status { get; init; }
    public DateTime VisitDate { get; init; }
    public string? Diagnosis { get; init; }
    public DateOnly? FollowUpDate { get; init; }
    public int ProcedureCount { get; init; }
    public int Version { get; init; } = 1;
    public int? SupersededByVisitId { get; init; }
}
