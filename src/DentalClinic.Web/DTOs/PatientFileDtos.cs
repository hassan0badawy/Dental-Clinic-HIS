// OWNER: P4 - (Phase 2) request / response shapes for patient files and for the aggregated patient profile

using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using Microsoft.AspNetCore.Http;

namespace DentalClinic.Web.DTOs;

// multipart/form-data sent by the "Upload file" form on the patient profile
public class UploadPatientFileRequest
{
    [Required(ErrorMessage = "Please choose a file to upload.")]
    public IFormFile? File { get; set; }

    // Scan / Report / Referral / Other (Other when omitted)
    public FileCategory? Category { get; set; }

    // Optional: attach the file to one of this patient's visits
    public int? VisitId { get; set; }

    [StringLength(500, ErrorMessage = "The description can be at most 500 characters.")]
    public string? Description { get; set; }
}

// One file as shown in the profile's Files tab
public sealed record PatientFileResponse(
    int FileId,
    int PatientId,
    int? VisitId,
    string Category,
    string FileName,
    string ContentType,
    long SizeBytes,
    string? Description,
    int? UploadedByUserId,
    string? UploadedByName,
    DateTime UploadedAt,
    string DownloadUrl,
    string ViewUrl)
{
    public static PatientFileResponse FromEntity(PatientFile file, string? uploadedByName) =>
        new(
            file.PatientFileId,
            file.PatientId,
            file.VisitId,
            file.Category.ToString(),
            file.OriginalFileName,
            file.ContentType,
            file.SizeBytes,
            file.Description,
            file.UploadedByUserId,
            uploadedByName,
            file.UploadedAt,
            $"/api/files/{file.PatientFileId}/download",
            $"/api/files/{file.PatientFileId}/download?inline=true");
}

// GET /api/patients/{id}/profile : everything the profile page needs in one request
public sealed record PatientProfileResponse(
    PatientResponse Patient,
    IReadOnlyList<AppointmentResponse> Appointments,
    IReadOnlyList<VisitResponse> Visits,
    IReadOnlyList<PatientFileResponse> Files,
    bool CanAccessRecord = true);
