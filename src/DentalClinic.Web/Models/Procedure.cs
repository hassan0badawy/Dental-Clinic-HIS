// (Phase 2) Medical procedure performed during a visit

using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.Models
{
    public class Procedure
    {
        [Key]
        public int ProcedureId { get; set; }

        public int VisitId { get; set; }
        public Visit? Visit { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public int? ToothNumber { get; set; }

        // Additional notes about the performed procedure.
        public string? Notes { get; set; }

        // Stores the date and time when the procedure was performed in UTC.
        public DateTime PerformedAt { get; set; } = DateTime.UtcNow;
    }
}
