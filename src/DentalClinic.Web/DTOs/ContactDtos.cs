// OWNER: P5 - (Phase 2) Public contact form and admin inbox DTOs

using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Models;

namespace DentalClinic.Web.DTOs;

public sealed class ContactRequest
{
    [Required(ErrorMessage = "Full name is required.")]
    [MaxLength(100, ErrorMessage = "Full name cannot exceed 100 characters.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email format.")]
    [MaxLength(100, ErrorMessage = "Email cannot exceed 100 characters.")]
    public string Email { get; set; } = string.Empty;

    [MaxLength(20, ErrorMessage = "Phone cannot exceed 20 characters.")]
    [ValidEgyptianPhone]
    public string? Phone { get; set; }

    [MaxLength(150, ErrorMessage = "Subject cannot exceed 150 characters.")]
    public string? Subject { get; set; }

    [Required(ErrorMessage = "Message is required.")]
    [MinLength(10, ErrorMessage = "Message must be at least 10 characters.")]
    [MaxLength(2000, ErrorMessage = "Message cannot exceed 2000 characters.")]
    public string Message { get; set; } = string.Empty;
}

public sealed class UpdateContactMessageReadRequest
{
    [Required(ErrorMessage = "IsRead is required.")]
    public bool? IsRead { get; set; }
}

public sealed record ContactMessageResponse(
    int ContactMessageId,
    string FullName,
    string Email,
    string? Phone,
    string? Subject,
    string Message,
    bool IsRead,
    DateTime CreatedAt)
{
    public static ContactMessageResponse FromEntity(ContactMessage entity) =>
        new(
            entity.ContactMessageId,
            entity.FullName,
            entity.Email,
            entity.Phone,
            entity.Subject,
            entity.Message,
            entity.IsRead,
            entity.CreatedAt);
}
