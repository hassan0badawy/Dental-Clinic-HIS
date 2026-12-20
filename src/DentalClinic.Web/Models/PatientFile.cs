// OWNER: P4 - (Phase 2) one uploaded file (scan / report / referral) that belongs to a patient.
// Only the METADATA lives in the database. The file itself is saved in the non-public "storage" folder
// under StoredFileName (a random GUID), so nobody can open it without going through FilesController.

using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.Models
{
    public class PatientFile
    {
        [Key]
        public int PatientFileId { get; set; }

        public int PatientId { get; set; }
        public Patient Patient { get; set; }

        // Optional: the visit this file was attached to (cleared if that visit is ever deleted)
        public int? VisitId { get; set; }
        public Visit? Visit { get; set; }

        public FileCategory Category { get; set; } = FileCategory.Other;

        // The name the user uploaded (shown in the UI and used when downloading)
        public string OriginalFileName { get; set; } = string.Empty;

        // The name on disk: <guid>.<ext>
        public string StoredFileName { get; set; } = string.Empty;

        public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public string? Description { get; set; }

        public int? UploadedByUserId { get; set; }
        public User? UploadedBy { get; set; }

        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    }
}
