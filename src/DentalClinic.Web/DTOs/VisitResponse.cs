// (Phase 2) Visit information as displayed in the patient profile

using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.DTOs;

public sealed class VisitResponse
{
    public int VisitId { get; init; }
    public int PatientId { get; init; }
    public int DoctorId { get; init; }
    public string? DoctorName { get; init; }
    public int? AppointmentId { get; init; }
    public VisitSource VisitSource { get; init; }
    public VisitType VisitType { get; init; }
    public VisitStatus Status { get; init; }
    public DateTime VisitDate { get; init; }
    public string? Diagnosis { get; init; }
    public string? ClinicalNotes { get; init; }
    public DateOnly? FollowUpDate { get; init; }
    public string? FollowUpNotes { get; init; }
    // Amendments: Version 1 is the original. Version 2+ replaces an older, locked version (PreviousVisitId).
    public int Version { get; init; } = 1;
    public int? PreviousVisitId { get; init; }
    public string? AmendmentReason { get; init; }
    public int? SupersededByVisitId { get; init; }   // set on an older version that has been replaced
    public IReadOnlyList<ProcedureResponse> Procedures { get; init; } = Array.Empty<ProcedureResponse>();

    // Maps a Visit entity to its response DTO.
    public static VisitResponse FromVisit(Visit v, string? doctorName, int? supersededByVisitId = null) => new()
    {
        VisitId = v.VisitId,
        PatientId = v.PatientId,
        DoctorId = v.DoctorId,
        DoctorName = doctorName,
        AppointmentId = v.AppointmentId,
        VisitSource = v.VisitSource,
        VisitType = v.VisitType,
        Status = v.Status,
        VisitDate = v.VisitDate,
        Diagnosis = v.Diagnosis,
        ClinicalNotes = v.ClinicalNotes,
        FollowUpDate = v.FollowUpDate,
        FollowUpNotes = v.FollowUpNotes,
        Version = v.Version,
        PreviousVisitId = v.PreviousVisitId,
        AmendmentReason = v.AmendmentReason,
        SupersededByVisitId = supersededByVisitId,

        // Sorts procedures by ID and maps each one to its response DTO.
        Procedures = v.Procedures
            .OrderBy(p => p.ProcedureId)
            .Select(ProcedureResponse.FromProcedure)
            .ToList()
    };
}