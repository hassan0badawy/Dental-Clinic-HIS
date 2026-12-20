// OWNER: P5 - (Phase 2) Public contact form messages managed by Admin

using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.Models;

public class ContactMessage
{
    [Key]
    public int ContactMessageId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Subject { get; set; }

    public string Message { get; set; } = string.Empty;

    public bool IsRead { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
