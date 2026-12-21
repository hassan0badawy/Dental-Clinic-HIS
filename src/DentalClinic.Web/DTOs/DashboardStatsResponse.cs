// OWNER: P5 - (Phase 2) Admin dashboard analytics DTOs

namespace DentalClinic.Web.DTOs;

public sealed class DashboardStatsResponse
{
    public int TotalPatients { get; set; }
    public int TotalDoctors { get; set; }
    public int ActiveDoctors { get; set; }
    public int TotalStaff { get; set; }
    public int TotalAppointments { get; set; }
    public int UpcomingAppointments { get; set; }
    public int CancelledAppointments { get; set; }
    public int TotalCompletedVisits { get; set; }
    public int UnreadContactMessages { get; set; }

    public IReadOnlyList<AppointmentStatusCountDto> AppointmentsByStatus { get; set; } = [];
    public IReadOnlyList<MonthlyVisitCountDto> CompletedVisitsPerMonth { get; set; } = [];
    public IReadOnlyList<DoctorWorkloadDto> DoctorWorkload { get; set; } = [];
}

public sealed record AppointmentStatusCountDto(string Status, int Count);

public sealed record MonthlyVisitCountDto(int Year, int Month, string Label, int Count);

public sealed class DoctorWorkloadDto
{
    public int DoctorId { get; set; }
    public string DoctorName { get; set; } = string.Empty;
    public string? Specialty { get; set; }
    public bool IsActive { get; set; }
    public int TotalAppointments { get; set; }
    public int UpcomingAppointments { get; set; }
    public int CompletedVisits { get; set; }
    public int InProgressVisits { get; set; }
}
