// STAND-IN for P2's work (local testing only). Replace it with P2's real Appointment.cs once it is pushed.
using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.Models
{
    public class Appointment
    {
        [Key]
        public int AppointmentId { get; set; }

        public int PatientId { get; set; }
        public Patient? Patient { get; set; }

        public int DoctorId { get; set; }
        public Doctor? Doctor { get; set; }

        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }

        public AppointmentStatus Status { get; set; } = AppointmentStatus.Booked;

        public string? GoogleEventId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}