// OWNER: P5 - (Phase 2) Admin dashboard analytics and statistics via EF Core & LINQ

using System.Globalization;
using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Services;

public sealed class StatsService
{
    private readonly ApplicationDbContext _db;

    public StatsService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardStatsResponse> GetDashboardStatsAsync(
        int months = 12,
        CancellationToken ct = default)
    {
        var totalPatients = await _db.Patients.AsNoTracking().CountAsync(ct);
        var totalDoctors = await _db.Doctors.AsNoTracking().CountAsync(ct);
        var activeDoctors = await _db.Doctors.AsNoTracking()
            .CountAsync(d => d.User != null && d.User.IsActive, ct);
        var totalStaff = await _db.Users.AsNoTracking()
            .CountAsync(u => u.Role == Role.Staff, ct);
        var totalAppointments = await _db.Appointments.AsNoTracking().CountAsync(ct);
        var now = DateTime.UtcNow;
        var upcomingAppointments = await _db.Appointments.AsNoTracking()
            .CountAsync(a => a.Status == AppointmentStatus.Booked && a.StartTime >= now, ct);
        var cancelledAppointments = await _db.Appointments.AsNoTracking()
            .CountAsync(a => a.Status == AppointmentStatus.Cancelled, ct);
        var totalCompletedVisits = await _db.Visits.AsNoTracking()
            .CountAsync(
                v => v.Status == VisitStatus.Completed
                    && !_db.Visits.Any(newer => newer.PreviousVisitId == v.VisitId),
                ct);
        var unreadContactMessages = await _db.ContactMessages.AsNoTracking()
            .CountAsync(m => !m.IsRead, ct);

        var appointmentsByStatus = await GetAppointmentsByStatusAsync(ct);
        var completedVisitsPerMonth = await GetCompletedVisitsPerMonthAsync(months, ct);
        var doctorWorkload = await GetDoctorWorkloadAsync(ct);

        return new DashboardStatsResponse
        {
            TotalPatients = totalPatients,
            TotalDoctors = totalDoctors,
            ActiveDoctors = activeDoctors,
            TotalStaff = totalStaff,
            TotalAppointments = totalAppointments,
            UpcomingAppointments = upcomingAppointments,
            CancelledAppointments = cancelledAppointments,
            TotalCompletedVisits = totalCompletedVisits,
            UnreadContactMessages = unreadContactMessages,
            AppointmentsByStatus = appointmentsByStatus,
            CompletedVisitsPerMonth = completedVisitsPerMonth,
            DoctorWorkload = doctorWorkload
        };
    }

    public async Task<IReadOnlyList<AppointmentStatusCountDto>> GetAppointmentsByStatusAsync(
        CancellationToken ct = default)
    {
        var counts = await _db.Appointments
            .AsNoTracking()
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        return Enum.GetValues<AppointmentStatus>()
            .Select(status => new AppointmentStatusCountDto(
                status.ToString(),
                counts.TryGetValue(status, out var count) ? count : 0))
            .ToList();
    }

    public async Task<IReadOnlyList<MonthlyVisitCountDto>> GetCompletedVisitsPerMonthAsync(
        int months = 12,
        CancellationToken ct = default)
    {
        months = Math.Clamp(months, 1, 24);
        var nowUtc = DateTime.UtcNow;
        var startMonth = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc)
            .AddMonths(-(months - 1));

        var grouped = await _db.Visits
            .AsNoTracking()
            .Where(v => v.Status == VisitStatus.Completed
                && v.VisitDate >= startMonth
                && !_db.Visits.Any(newer => newer.PreviousVisitId == v.VisitId))
            .GroupBy(v => new { v.VisitDate.Year, v.VisitDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
            .ToListAsync(ct);

        var lookup = grouped.ToDictionary(x => (x.Year, x.Month), x => x.Count);
        var result = new List<MonthlyVisitCountDto>(months);

        for (var i = 0; i < months; i++)
        {
            var monthDate = startMonth.AddMonths(i);
            var count = lookup.TryGetValue((monthDate.Year, monthDate.Month), out var c) ? c : 0;
            result.Add(new MonthlyVisitCountDto(
                monthDate.Year,
                monthDate.Month,
                monthDate.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                count));
        }

        return result;
    }

    public async Task<IReadOnlyList<DoctorWorkloadDto>> GetDoctorWorkloadAsync(
        CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;

        var doctors = await _db.Doctors
            .AsNoTracking()
            .Select(d => new
            {
                d.DoctorId,
                DoctorName = d.User!.FullName,
                d.Specialty,
                IsActive = d.User!.IsActive
            })
            .ToListAsync(ct);

        var appointmentStats = await _db.Appointments
            .AsNoTracking()
            .GroupBy(a => a.DoctorId)
            .Select(g => new
            {
                DoctorId = g.Key,
                TotalAppointments = g.Count(),
                UpcomingAppointments = g.Count(a => a.Status == AppointmentStatus.Booked && a.StartTime >= nowUtc)
            })
            .ToDictionaryAsync(x => x.DoctorId, ct);

        var visitStats = await _db.Visits
            .AsNoTracking()
            .Where(v => !_db.Visits.Any(newer => newer.PreviousVisitId == v.VisitId))
            .GroupBy(v => v.DoctorId)
            .Select(g => new
            {
                DoctorId = g.Key,
                CompletedVisits = g.Count(v => v.Status == VisitStatus.Completed),
                InProgressVisits = g.Count(v => v.Status == VisitStatus.InProgress)
            })
            .ToDictionaryAsync(x => x.DoctorId, ct);

        return doctors
            .Select(d =>
            {
                appointmentStats.TryGetValue(d.DoctorId, out var appt);
                visitStats.TryGetValue(d.DoctorId, out var visit);

                return new DoctorWorkloadDto
                {
                    DoctorId = d.DoctorId,
                    DoctorName = d.DoctorName,
                    Specialty = d.Specialty,
                    IsActive = d.IsActive,
                    TotalAppointments = appt?.TotalAppointments ?? 0,
                    UpcomingAppointments = appt?.UpcomingAppointments ?? 0,
                    CompletedVisits = visit?.CompletedVisits ?? 0,
                    InProgressVisits = visit?.InProgressVisits ?? 0
                };
            })
            .OrderByDescending(x => x.CompletedVisits + x.TotalAppointments)
            .ThenBy(x => x.DoctorName)
            .ToList();
    }
}
