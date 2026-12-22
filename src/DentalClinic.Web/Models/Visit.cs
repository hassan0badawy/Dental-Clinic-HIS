// (Phase 2) Visit: Diagnosis, Clinical Notes, and Follow-up

using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.Models
{
    public class Visit
    {
        [Key]
        public int VisitId { get; set; }

        // The foreign key referencing the patient associated with this visit.
        public int PatientId { get; set; }
        // Navigation property to access the related patient.
        public Patient? Patient { get; set; }

        public int DoctorId { get; set; }
        public Doctor? Doctor { get; set; }

        public int? AppointmentId { get; set; }
        public Appointment? Appointment { get; set; }

        public VisitSource VisitSource { get; set; } = VisitSource.WalkIn;
        public VisitType VisitType { get; set; }
        public VisitStatus Status { get; set; } = VisitStatus.InProgress;
        public DateTime VisitDate { get; set; } = DateTime.UtcNow;

        public string? Diagnosis { get; set; }      
        public string? ClinicalNotes { get; set; }

        public DateOnly? FollowUpDate { get; set; } 
        public string? FollowUpNotes { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Amendments: a completed/cancelled visit is never edited. Instead a NEW visit is created from it
        // (PreviousVisitId points to the older version, Version counts 1, 2, 3...). Both stay in the history.
        public int? PreviousVisitId { get; set; }
        public Visit? PreviousVisit { get; set; }
        public int Version { get; set; } = 1;
        public string? AmendmentReason { get; set; }

        public List<Procedure> Procedures { get; set; } = new();
    }
}
