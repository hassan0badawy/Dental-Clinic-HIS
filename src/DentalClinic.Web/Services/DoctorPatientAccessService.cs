using System.Security.Claims;
using DentalClinic.Web.Data;
using DentalClinic.Web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Services;

public sealed class DoctorPatientAccessService(ApplicationDbContext db)
{
    public async Task<int?> GetDoctorIdAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        if (!int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return null;
        return await db.Doctors.AsNoTracking().Where(d => d.UserId == userId)
            .Select(d => (int?)d.DoctorId).FirstOrDefaultAsync(ct);
    }

    public async Task<bool> CanAccessPatientAsync(ClaimsPrincipal user, int patientId, CancellationToken ct)
    {
        if (!user.IsInRole("Doctor")) return true;
        var doctorId = await GetDoctorIdAsync(user, ct);
        if (doctorId is null) return false;
        return await db.Visits.AnyAsync(v => v.PatientId == patientId && v.DoctorId == doctorId
                && v.Status != VisitStatus.Cancelled, ct)
            || await db.Appointments.AnyAsync(a => a.PatientId == patientId && a.DoctorId == doctorId
                && (a.Status == AppointmentStatus.Booked || a.Status == AppointmentStatus.Completed), ct);
    }

    public async Task<bool> CanAccessFileAsync(ClaimsPrincipal user, int fileId, CancellationToken ct)
    {
        if (!user.IsInRole("Doctor")) return true;
        var patientId = await db.PatientFiles.AsNoTracking().Where(f => f.PatientFileId == fileId)
            .Select(f => (int?)f.PatientId).FirstOrDefaultAsync(ct);
        return patientId is not null && await CanAccessPatientAsync(user, patientId.Value, ct);
    }

    public async Task<bool> HasPriorVisitAsync(int patientId, int doctorId, CancellationToken ct)
        => await db.Visits.AnyAsync(v => v.PatientId == patientId && v.DoctorId == doctorId
            && v.Status != VisitStatus.Cancelled, ct);
}
