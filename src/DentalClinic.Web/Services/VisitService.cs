// OWNER: P3 - (Phase 2) Business logic for visits, procedures and the patient's visit history

using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Services;

// The service holds the business rules. The controller only receives HTTP requests and calls it.
// Rules implemented here:
//   1. A visit must belong to an existing patient and an existing doctor.
//   2. Only an InProgress visit can be edited.
//   3. Status can only go InProgress -> Completed / Cancelled (then it is locked).
//   4. Completing a visit also completes its linked appointment.
public sealed class VisitService
{
    // EF Core database context (injected by ASP.NET - registered in Program.cs)
    private readonly ApplicationDbContext _db;

    public VisitService(ApplicationDbContext db)
    {
        _db = db;
    }

    // ---------- Reading ----------

    // A patient's visit history, newest first. Returns null if the patient does not exist.
    public async Task<List<VisitResponse>?> GetByPatientAsync(int patientId, CancellationToken ct = default)
    {
        if (!await _db.Patients.AnyAsync(p => p.PatientId == patientId, ct))
            return null;

        var visits = await _db.Visits
            .AsNoTracking()
            .Include(v => v.Procedures)
            .Where(v => v.PatientId == patientId)
            .OrderByDescending(v => v.VisitDate)
            .ThenByDescending(v => v.VisitId)
            .ToListAsync(ct);

        var names = await GetDoctorNamesAsync(visits.Select(v => v.DoctorId), ct);
        return visits.Select(v => ToResponse(v, names)).ToList();
    }

    // The signed-in doctor's own page: doctor info + all of the doctor's visits (newest first).
    // Returns null if this user account has no Doctor record.
    public async Task<DoctorHomeResponse?> GetDoctorHomeAsync(int userId, CancellationToken ct = default)
    {
        // Doctor accounts created before the Doctor record existed get one on first visit to their page.
        if (!await _db.Doctors.AnyAsync(d => d.UserId == userId, ct))
        {
            var isDoctorUser = await _db.Users.AnyAsync(u => u.UserId == userId && u.Role == Role.Doctor && u.IsActive, ct);
            if (!isDoctorUser) return null;
            _db.Doctors.Add(new Doctor { UserId = userId });
            await _db.SaveChangesAsync(ct);
        }

        var doctor = await _db.Doctors
            .AsNoTracking()
            .Where(d => d.UserId == userId)
            .Select(d => new { d.DoctorId, FullName = d.User!.FullName, d.Specialty })
            .FirstAsync(ct);

        var visits = await _db.Visits
            .AsNoTracking()
            .Where(v => v.DoctorId == doctor.DoctorId)
            .OrderByDescending(v => v.VisitDate)
            .ThenByDescending(v => v.VisitId)
            .Take(300)
            .Select(v => new DoctorVisitItem
            {
                VisitId = v.VisitId,
                PatientId = v.PatientId,
                PatientName = v.Patient!.FullName,
                VisitType = v.VisitType,
                Status = v.Status,
                VisitDate = v.VisitDate,
                Diagnosis = v.Diagnosis,
                FollowUpDate = v.FollowUpDate,
                ProcedureCount = v.Procedures.Count
            })
            .ToListAsync(ct);

        return new DoctorHomeResponse
        {
            DoctorId = doctor.DoctorId,
            FullName = doctor.FullName,
            Specialty = doctor.Specialty,
            Visits = visits
        };
    }

    // The Doctor record that belongs to a login account (created on first use for doctor accounts).
    // Returns null if the account is not an active doctor.
    public async Task<int?> GetDoctorIdForUserAsync(int userId, CancellationToken ct = default)
    {
        var existing = await _db.Doctors
            .AsNoTracking()
            .Where(d => d.UserId == userId)
            .Select(d => (int?)d.DoctorId)
            .FirstOrDefaultAsync(ct);
        if (existing is not null) return existing;

        var isDoctorUser = await _db.Users.AnyAsync(u => u.UserId == userId && u.Role == Role.Doctor && u.IsActive, ct);
        if (!isDoctorUser) return null;

        var doctor = new Doctor { UserId = userId };
        _db.Doctors.Add(doctor);
        await _db.SaveChangesAsync(ct);
        return doctor.DoctorId;
    }

    public async Task<VisitResponse?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var visit = await _db.Visits
            .AsNoTracking()
            .Include(v => v.Procedures)
            .FirstOrDefaultAsync(v => v.VisitId == id, ct);

        if (visit is null) return null;
        var names = await GetDoctorNamesAsync(new[] { visit.DoctorId }, ct);
        return ToResponse(visit, names);
    }

    // ---------- Writing ----------

    public async Task<VisitResponse> CreateAsync(CreateVisitRequest request, CancellationToken ct = default)
    {
        if (!await _db.Patients.AnyAsync(p => p.PatientId == request.PatientId, ct))
            throw Invalid("PatientId", "Patient not found.");

        await EnsureDoctorExistsAsync(request.DoctorId, ct);

        // If the visit comes from an appointment, that appointment must exist and belong to the same patient
        if (request.AppointmentId is int apptId &&
            !await _db.Appointments.AnyAsync(a => a.AppointmentId == apptId && a.PatientId == request.PatientId, ct))
        {
            throw Invalid("AppointmentId", "Appointment not found for this patient.");
        }

        var visit = new Visit
        {
            PatientId = request.PatientId,
            AppointmentId = request.AppointmentId,
            Status = VisitStatus.InProgress
        };

        ApplyFields(visit, request);
        _db.Visits.Add(visit);
        await _db.SaveChangesAsync(ct);
        return ToResponse(visit, await GetDoctorNamesAsync(new[] { visit.DoctorId }, ct));
    }

    // Returns null if the visit does not exist. Throws VisitLockedException if the visit is locked.
    public async Task<VisitResponse?> UpdateAsync(int id, UpdateVisitRequest request, CancellationToken ct = default)
    {
        var visit = await _db.Visits
            .Include(v => v.Procedures)
            .FirstOrDefaultAsync(v => v.VisitId == id, ct);
        if (visit is null) return null;

        if (visit.Status != VisitStatus.InProgress)
            throw new VisitLockedException($"This visit is {visit.Status.ToString().ToLower()} and can no longer be edited.");

        await EnsureDoctorExistsAsync(request.DoctorId, ct);
        ApplyFields(visit, request);
        await _db.SaveChangesAsync(ct);
        return ToResponse(visit, await GetDoctorNamesAsync(new[] { visit.DoctorId }, ct));
    }

    // Only InProgress -> Completed or Cancelled is allowed. After that the visit is locked.
    public async Task<VisitResponse?> UpdateStatusAsync(int id, VisitStatus newStatus, CancellationToken ct = default)
    {
        var visit = await _db.Visits
            .Include(v => v.Procedures)
            .FirstOrDefaultAsync(v => v.VisitId == id, ct);
        if (visit is null) return null;

        if (visit.Status != VisitStatus.InProgress)
            throw new VisitLockedException($"This visit is already {visit.Status.ToString().ToLower()}.");

        if (newStatus == VisitStatus.InProgress)
            throw Invalid("Status", "Status must be Completed or Cancelled.");

        visit.Status = newStatus;

        // If a visit linked to an appointment is completed, mark the appointment as Completed too
        // (once P2's real AppointmentService exists, call it here instead of editing the appointment directly)
        if (newStatus == VisitStatus.Completed && visit.AppointmentId is int apptId)
        {
            var appointment = await _db.Appointments.FirstOrDefaultAsync(a => a.AppointmentId == apptId, ct);
            if (appointment is not null && appointment.Status == AppointmentStatus.Booked)
                appointment.Status = AppointmentStatus.Completed;
        }

        await _db.SaveChangesAsync(ct);
        return ToResponse(visit, await GetDoctorNamesAsync(new[] { visit.DoctorId }, ct));
    }

    // ---------- helpers ----------

    // Copies the request fields onto the entity (shared by Create and Update)
    private void ApplyFields(Visit visit, UpdateVisitRequest r)
    {
        visit.DoctorId = r.DoctorId;
        visit.VisitType = r.VisitType;
        visit.VisitDate = NormalizeDate(r.VisitDate);
        visit.Diagnosis = Clean(r.Diagnosis);
        visit.ClinicalNotes = Clean(r.ClinicalNotes);
        visit.FollowUpDate = r.FollowUpDate;
        visit.FollowUpNotes = Clean(r.FollowUpNotes);

        if (visit.FollowUpDate is { } followUp &&
            followUp < DateOnly.FromDateTime(visit.VisitDate))
        {
            throw Invalid("FollowUpDate", "Follow-up date cannot be before the visit date.");
        }

        // Remove the old procedures and add the new ones (the frontend always sends the full list)
        _db.Procedures.RemoveRange(visit.Procedures.ToList());
        visit.Procedures.Clear();
        foreach (var p in r.Procedures)
        {
            visit.Procedures.Add(new Procedure
            {
                Name = p.Name.Trim(),
                ToothNumber = p.ToothNumber,
                Notes = Clean(p.Notes),
                PerformedAt = visit.VisitDate
            });
        }
    }

    private static DateTime NormalizeDate(DateTime? value)
    {
        if (value is null) return DateTime.UtcNow;
        var date = value.Value;
        return date.Kind switch
        {
            DateTimeKind.Utc => date,
            DateTimeKind.Local => date.ToUniversalTime(),
            _ => DateTime.SpecifyKind(date, DateTimeKind.Utc)
        };
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static VisitValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    private async Task EnsureDoctorExistsAsync(int doctorId, CancellationToken ct)
    {
        if (!await _db.Doctors.AnyAsync(d => d.DoctorId == doctorId, ct))
            throw Invalid("DoctorId", "Doctor not found.");
    }

    // Maps doctorId -> doctor's full name (taken from the User table)
    private async Task<Dictionary<int, string>> GetDoctorNamesAsync(IEnumerable<int> doctorIds, CancellationToken ct)
    {
        var ids = doctorIds.Distinct().ToList();
        return await _db.Doctors
            .AsNoTracking()
            .Where(d => ids.Contains(d.DoctorId))
            .Select(d => new { d.DoctorId, Name = d.User!.FullName })
            .ToDictionaryAsync(x => x.DoctorId, x => x.Name, ct);
    }

    private static VisitResponse ToResponse(Visit visit, Dictionary<int, string> doctorNames) =>
        VisitResponse.FromVisit(visit, doctorNames.TryGetValue(visit.DoctorId, out var name) ? name : null);
}