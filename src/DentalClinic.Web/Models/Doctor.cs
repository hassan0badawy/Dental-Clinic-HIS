// OWNER: P1 - (Phase 2) el specialty w el bio w el Google Calendar ID

using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.Models;

/// <summary>
/// Professional profile for a clinic doctor, linked one-to-one with a User account.
/// </summary>
public class Doctor
{
    [Key]
    public int DoctorId { get; set; }

    public int UserId { get; set; }

    public User User { get; set; } = null!;

    public string Specialty { get; set; } = string.Empty;

    public string? Bio { get; set; }

    public string? CalendarId { get; set; }
}
