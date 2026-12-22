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
//   5. A Scheduled visit needs a matching appointment (same patient and doctor, not cancelled / no-show);
//      a WalkIn visit has none. One visit per appointment.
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

        // previous version id -> the newer version that replaced it
        var replacedBy = visits
            .Where(v => v.PreviousVisitId != null)
            .ToDictionary(v => v.PreviousVisitId!.Value, v => v.VisitId);

        return visits
            .Select(v => ToResponse(v, names, replacedBy.TryGetValue(v.VisitId, out var newer) ? newer : null))
            .ToList();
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
                VisitSource = v.VisitSource,
                VisitType = v.VisitType,
                Status = v.Status,
                VisitDate = v.VisitDate,
                Diagnosis = v.Diagnosis,
                FollowUpDate = v.FollowUpDate,
                ProcedureCount = v.Procedures.Count,
                Version = v.Version,
                SupersededByVisitId = _db.Visits
                    .Where(x => x.PreviousVisitId == v.VisitId)
                    .Select(x => (int?)x.VisitId)
                    .FirstOrDefault()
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
        var supersededBy = await _db.Visits
            .Where(v => v.PreviousVisitId == id)
            .Select(v => (int?)v.VisitId)
            .FirstOrDefaultAsync(ct);
        return ToResponse(visit, names, supersededBy);
    }

    // ---------- Writing ----------

    public async Task<VisitResponse> CreateAsync(CreateVisitRequest request, CancellationToken ct = default)
    {
        if (!await _db.Patients.AnyAsync(p => p.PatientId == request.PatientId, ct))
            throw Invalid("PatientId", "Patient not found.");

        await EnsureDoctorExistsAsync(request.DoctorId, ct);

        var source = request.VisitSource
            ?? (request.AppointmentId is null ? VisitSource.WalkIn : VisitSource.Scheduled);

        if (source == VisitSource.WalkIn && request.AppointmentId is not null)
            throw Invalid("AppointmentId", "A walk-in visit cannot be linked to an appointment.");

        if (source == VisitSource.Scheduled)
        {
            if (request.AppointmentId is not int apptId)
                throw Invalid("AppointmentId", "A scheduled visit must be linked to an appointment.");
            await EnsureAppointmentUsableAsync(apptId, request.PatientId, request.DoctorId, ct);
        }

        var visit = new Visit
        {
            PatientId = request.PatientId,
            AppointmentId = request.AppointmentId,
            VisitSource = source,
            Status = VisitStatus.InProgress
        };

        ApplyFields(visit, request);
        _db.Visits.Add(visit);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (visit.AppointmentId is not null)
        {
            // two requests at the same moment: the unique index rejects the second one
            throw Invalid("AppointmentId", "This appointment already has a visit.");
        }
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
        EnsureScheduledDoctorUnchanged(visit, request.DoctorId);
        ApplyFields(visit, request);
        await _db.SaveChangesAsync(ct);
        return ToResponse(visit, await GetDoctorNamesAsync(new[] { visit.DoctorId }, ct));
    }

    // Amend a Completed/Cancelled visit: the old version is NOT changed. A new InProgress visit (Version + 1)
    // is created from the request and linked to it, so the history keeps both.
    // Returns null if the visit does not exist.
    public async Task<VisitResponse?> AmendAsync(int id, AmendVisitRequest request, CancellationToken ct = default)
    {
        var original = await _db.Visits.AsNoTracking().FirstOrDefaultAsync(v => v.VisitId == id, ct);
        if (original is null) return null;

        if (original.Status == VisitStatus.InProgress)
            throw new VisitLockedException("This visit is still in progress. Edit it directly instead of amending it.");

        if (await _db.Visits.AnyAsync(v => v.PreviousVisitId == id, ct))
            throw new VisitLockedException("This visit has already been amended. Amend its latest version instead.");

        var reason = Clean(request.AmendmentReason);
        if (reason is null || reason.Length < 5)
            throw Invalid("AmendmentReason", "Please explain why this visit is being amended (at least 5 characters).");
        if (reason.Length > 500)
            throw Invalid("AmendmentReason", "The reason can be at most 500 characters.");

        await EnsureDoctorExistsAsync(request.DoctorId, ct);

        EnsureScheduledDoctorUnchanged(original, request.DoctorId);

        // Amending a cancelled scheduled visit re-activates it: the appointment must still be free.
        if (original.Status == VisitStatus.Cancelled && original.AppointmentId is int linkedId)
            await EnsureAppointmentUsableAsync(linkedId, original.PatientId, request.DoctorId, ct);

        var amended = new Visit
        {
            PatientId = original.PatientId,
            AppointmentId = original.AppointmentId,
            VisitSource = original.VisitSource,
            PreviousVisitId = original.VisitId,
            Version = original.Version + 1,
            AmendmentReason = reason,
            Status = VisitStatus.InProgress
        };

        ApplyFields(amended, request);
        _db.Visits.Add(amended);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // two people amended the same visit at the same moment (unique index on PreviousVisitID)
            throw new VisitLockedException("This visit has already been amended. Amend its latest version instead.");
        }

        return ToResponse(amended, await GetDoctorNamesAsync(new[] { amended.DoctorId }, ct));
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

    private async Task EnsureAppointmentUsableAsync(int appointmentId, int patientId, int doctorId, CancellationToken ct)
    {
        var appointment = await _db.Appointments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.AppointmentId == appointmentId, ct);

        if (appointment is null || appointment.PatientId != patientId)
            throw Invalid("AppointmentId", "Appointment not found for this patient.");
        if (appointment.DoctorId != doctorId)
            throw Invalid("DoctorId", "The visit doctor must be the doctor assigned to the appointment.");
        if (appointment.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
            throw Invalid("AppointmentId", "A visit cannot be created from a cancelled or no-show appointment.");
        if (await _db.Visits.AnyAsync(v => v.AppointmentId == appointmentId && v.Status != VisitStatus.Cancelled, ct))
            throw Invalid("AppointmentId", "This appointment already has a visit.");
    }

    private static void EnsureScheduledDoctorUnchanged(Visit visit, int doctorId)
    {
        if (visit.AppointmentId is not null && visit.DoctorId != doctorId)
            throw Invalid("DoctorId", "The doctor of a scheduled visit is fixed by its appointment.");
    }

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

    private static VisitResponse ToResponse(Visit visit, Dictionary<int, string> doctorNames, int? supersededByVisitId = null) =>
        VisitResponse.FromVisit(visit, doctorNames.TryGetValue(visit.DoctorId, out var name) ? name : null, supersededByVisitId);
}