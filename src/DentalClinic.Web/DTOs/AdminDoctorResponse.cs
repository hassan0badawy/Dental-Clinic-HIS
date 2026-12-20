using DentalClinic.Web.Models;

namespace DentalClinic.Web.DTOs;

public sealed class AdminDoctorResponse
{
    public int DoctorId { get; init; }
    public int UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public string? Address { get; init; }
    public string Specialty { get; init; } = string.Empty;
    public string? Bio { get; init; }
    public string? CalendarId { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }

    public static AdminDoctorResponse FromEntity(Doctor doctor) => new()
    {
        DoctorId = doctor.DoctorId,
        UserId = doctor.UserId,
        FullName = doctor.User.FullName,
        Email = doctor.User.Email,
        Phone = doctor.User.Phone,
        Address = doctor.User.Address,
        Specialty = doctor.Specialty,
        Bio = doctor.Bio,
        CalendarId = doctor.CalendarId,
        IsActive = doctor.User.IsActive,
        CreatedAt = doctor.User.CreatedAt
    };
}
