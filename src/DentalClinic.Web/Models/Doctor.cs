// STAND-IN for P1's work (local testing only). Replace it with P1's real Doctor.cs once it is pushed.
using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.Models
{
    public class Doctor
    {
        [Key]
        public int DoctorId { get; set; }

        // The doctor's login account
        public int UserId { get; set; }
        public User? User { get; set; }

        public string? Specialty { get; set; }        // specialty
        public string? Bio { get; set; }
        public string? GoogleCalendarId { get; set; } // used by the Google Calendar integration (P2)
    }
}