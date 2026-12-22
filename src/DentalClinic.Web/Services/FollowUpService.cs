using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Services;

public sealed class FollowUpService(ApplicationDbContext db)
{
    public async Task<IReadOnlyList<FollowUpItemDto>> GetPendingFollowUpsAsync(
        int? patientId = null,
        CancellationToken ct = default)
    {
        var query = db.Visits
            .AsNoTracking()
            .Where(v => v.Status == VisitStatus.Completed
                        && !db.Visits.Any(newer => newer.PreviousVisitId == v.VisitId));

        if (patientId.HasValue)
        {
            query = query.Where(v => v.PatientId == patientId.Value);
        }

        var completedVisits = await query
            .Select(v => new
            {
                v.VisitId,
                v.AppointmentId,
                v.PatientId,
                PatientName = v.Patient!.FullName,
                PatientPhone = v.Patient!.Phone,
                v.DoctorId,
                DoctorName = v.Doctor!.User!.FullName,
                v.VisitDate,
                v.FollowUpDate,
                v.FollowUpNotes
            })
            .ToListAsync(ct);

        var latestWithFollowUp = completedVisits
            .GroupBy(v => new { v.PatientId, v.DoctorId })
            .Select(g => g.OrderByDescending(v => v.VisitDate).ThenByDescending(v => v.VisitId).First())
            .Where(v => v.FollowUpDate.HasValue)
            .ToList();

        if (latestWithFollowUp.Count == 0)
        {
            return Array.Empty<FollowUpItemDto>();
        }

        var patientIds = latestWithFollowUp.Select(v => v.PatientId).Distinct().ToList();
        var doctorIds = latestWithFollowUp.Select(v => v.DoctorId).Distinct().ToList();

        var activeAppointments = await db.Appointments
            .AsNoTracking()
            .Where(a => patientIds.Contains(a.PatientId)
                        && doctorIds.Contains(a.DoctorId)
                        && (a.Status == AppointmentStatus.Booked || a.Status == AppointmentStatus.Completed))
            .Select(a => new { a.PatientId, a.DoctorId, a.StartTime })
            .ToListAsync(ct);

        var pending = latestWithFollowUp
            .Where(v => !activeAppointments.Any(a =>
                a.PatientId == v.PatientId
                && a.DoctorId == v.DoctorId
                && a.StartTime > v.VisitDate))
            .OrderBy(v => v.FollowUpDate!.Value)
            .ThenBy(v => v.VisitId)
            .Select(v => new FollowUpItemDto(
                v.VisitId,
                v.AppointmentId,
                v.PatientId,
                v.PatientName,
                v.PatientPhone,
                v.DoctorId,
                v.DoctorName,
                v.FollowUpDate!.Value,
                v.FollowUpNotes))
            .ToList();

        return pending;
    }
}
