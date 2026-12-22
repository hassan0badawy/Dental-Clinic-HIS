using System.Security.Claims;
using System.Data;
using System.Data.Common;
using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services.Calendar;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace DentalClinic.Web.Services;

public sealed class SchedulingOptions
{
    public string WorkingHoursStart { get; set; } = "09:00";
    public string WorkingHoursEnd { get; set; } = "16:30";
    public int SlotLengthMinutes { get; set; } = 15;
    public string[] WorkingDays { get; set; } =
        [nameof(DayOfWeek.Saturday), nameof(DayOfWeek.Sunday), nameof(DayOfWeek.Monday),
         nameof(DayOfWeek.Tuesday), nameof(DayOfWeek.Wednesday), nameof(DayOfWeek.Thursday)];
    public string TimeZone { get; set; } = "Africa/Cairo";
}

public sealed class AppointmentService
{
    private readonly ApplicationDbContext _db;
    private readonly ICalendarService _calendar;
    private readonly ILogger<AppointmentService> _logger;
    private readonly SchedulingOptions _options;

    public AppointmentService(ApplicationDbContext db, ICalendarService calendar,
        IConfiguration configuration, ILogger<AppointmentService> logger)
    {
        _db = db;
        _calendar = calendar;
        _logger = logger;
        _options = new SchedulingOptions();
        configuration.GetSection("Scheduling").Bind(_options);
    }

    public async Task<PagedResult<AppointmentResponse>> GetAsync(int? doctorId, int? patientId,
        DateTime? from, DateTime? to, AppointmentStatus? status, int page, int pageSize, CancellationToken ct,
        string? view = null, DateOnly? date = null)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Appointments.AsNoTracking().Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d.User).AsQueryable();
        if (doctorId.HasValue) query = query.Where(a => a.DoctorId == doctorId.Value);
        if (patientId.HasValue) query = query.Where(a => a.PatientId == patientId.Value);
        if (from.HasValue) query = query.Where(a => a.StartTime >= ToUtc(from.Value));
        if (to.HasValue) query = query.Where(a => a.StartTime <= ToUtc(to.Value));
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);

        var sortDesc = false;
        if (date.HasValue)
        {
            var zone = GetTimeZone();
            var localStart = date.Value.ToDateTime(TimeOnly.MinValue);
            var startUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localStart, DateTimeKind.Unspecified), zone);
            var endUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localStart.AddDays(1), DateTimeKind.Unspecified), zone);
            query = query.Where(a => a.StartTime >= startUtc && a.StartTime < endUtc);
        }
        else if (string.Equals(view, "upcoming", StringComparison.OrdinalIgnoreCase))
        {
            var zone = GetTimeZone();
            var localToday = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date;
            var todayStartUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localToday, DateTimeKind.Unspecified), zone);
            query = query.Where(a => a.StartTime >= todayStartUtc);
        }
        else if (string.Equals(view, "past", StringComparison.OrdinalIgnoreCase))
        {
            var zone = GetTimeZone();
            var localToday = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date;
            var todayStartUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localToday, DateTimeKind.Unspecified), zone);
            query = query.Where(a => a.StartTime < todayStartUtc);
            sortDesc = true;
        }

        var total = await query.CountAsync(ct);
        var ordered = sortDesc ? query.OrderByDescending(a => a.StartTime) : query.OrderBy(a => a.StartTime);
        var items = await ordered.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var responses = items.Select(ToResponse).ToList();
        await AttachVisitIdsAsync(responses, ct);
        return new PagedResult<AppointmentResponse>(
            responses,
            page,
            pageSize,
            total,
            (int)Math.Ceiling(total / (double)pageSize));
    }

    public async Task<AppointmentResponse?> GetByIdAsync(int id, CancellationToken ct)
    {
        var appointment = await _db.Appointments.AsNoTracking()
            .Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d.User)
            .FirstOrDefaultAsync(a => a.AppointmentId == id, ct);
        if (appointment is null) return null;
        var response = ToResponse(appointment);
        await AttachVisitIdsAsync([response], ct);
        return response;
    }

    public async Task<List<AppointmentResponse>> GetByPatientAsync(int patientId, CancellationToken ct)
    {
        var appointments = await _db.Appointments.AsNoTracking()
            .Include(a => a.Patient)
            .Include(a => a.Doctor).ThenInclude(d => d.User)
            .Where(a => a.PatientId == patientId)
            .OrderByDescending(a => a.StartTime)
            .ThenByDescending(a => a.AppointmentId)
            .ToListAsync(ct);

        var responses = appointments.Select(ToResponse).ToList();
        await AttachVisitIdsAsync(responses, ct);
        return responses;
    }

    public async Task<int?> GetDoctorIdForUserAsync(int userId, CancellationToken ct)
        => await _db.Doctors.AsNoTracking().Where(d => d.UserId == userId).Select(d => (int?)d.DoctorId).FirstOrDefaultAsync(ct);

    public async Task<AppointmentResponse> BookAsync(BookAppointmentRequest request, CancellationToken ct = default)
    {
        var startUtc = ToUtc(request.StartTime);
        var duration = request.DurationMinutes ?? _options.SlotLengthMinutes;
        ValidateDuration(duration);
        await ValidateScheduleAsync(startUtc, duration, ct);

        var patient = await _db.Patients.FirstOrDefaultAsync(p => p.PatientId == request.PatientId, ct)
            ?? throw Invalid("PatientId", "Patient not found.");
        var doctor = await _db.Doctors.Include(d => d.User).FirstOrDefaultAsync(d => d.DoctorId == request.DoctorId, ct)
            ?? throw Invalid("DoctorId", "Doctor not found.");
        if (!doctor.User.IsActive) throw Invalid("DoctorId", "The doctor account is inactive.");

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await EnsureDailyAppointmentLimitAsync(
                request.PatientId, request.DoctorId, startUtc, null, ct);
            await EnsureNoConflictsAsync(request.PatientId, request.DoctorId, startUtc, startUtc.AddMinutes(duration), null, ct);
            var appointment = new Appointment
            {
                PatientId = request.PatientId,
                DoctorId = request.DoctorId,
                StartTime = startUtc,
                EndTime = startUtc.AddMinutes(duration),
                Status = AppointmentStatus.Booked,
                Notes = Clean(request.Notes),
                CalendarSyncStatus = string.IsNullOrWhiteSpace(doctor.CalendarId)
                    ? CalendarSyncStatus.NotSynced : CalendarSyncStatus.NotSynced,
                CreatedAt = DateTime.UtcNow
            };
            _db.Appointments.Add(appointment);
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await SyncCreateAsync(appointment, patient.FullName, doctor, ct);
            await _db.Entry(appointment).ReloadAsync(ct);
            appointment.Patient = patient;
            appointment.Doctor = doctor;
            return ToResponse(appointment);
        }
        catch (Exception ex) when (IsWriteConflict(ex))
        {
            throw new AppointmentConflictException("The appointment could not be booked because of a scheduling conflict.");
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.SerializationFailure)
        {
            throw new AppointmentConflictException("The appointment could not be booked because of a scheduling conflict.");
        }
    }

    public async Task<AppointmentResponse?> RescheduleAsync(int id, RescheduleRequest request, CancellationToken ct = default)
    {
        var appointment = await _db.Appointments.Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d.User)
            .FirstOrDefaultAsync(a => a.AppointmentId == id, ct);
        if (appointment is null) return null;
        if (appointment.Status != AppointmentStatus.Booked)
            throw new AppointmentConflictException("Only booked appointments can be rescheduled.");
        await EnsureNoActiveVisitAsync(id, ct);

        var duration = request.DurationMinutes ?? (int)(appointment.EndTime - appointment.StartTime).TotalMinutes;
        ValidateDuration(duration);
        var startUtc = ToUtc(request.StartTime);
        await ValidateScheduleAsync(startUtc, duration, ct);

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await EnsureDailyAppointmentLimitAsync(
                appointment.PatientId, appointment.DoctorId, startUtc, appointment.AppointmentId, ct);
            await EnsureNoConflictsAsync(appointment.PatientId, appointment.DoctorId, startUtc,
                startUtc.AddMinutes(duration), appointment.AppointmentId, ct);
            appointment.StartTime = startUtc;
            appointment.EndTime = startUtc.AddMinutes(duration);
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await SyncUpdateAsync(appointment, ct);
            await _db.Entry(appointment).ReloadAsync(ct);
            appointment.Patient ??= await _db.Patients.FindAsync([appointment.PatientId], ct);
            return ToResponse(appointment);
        }
        catch (Exception ex) when (IsWriteConflict(ex))
        {
            throw new AppointmentConflictException("The appointment could not be rescheduled because of a scheduling conflict.");
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.SerializationFailure)
        {
            throw new AppointmentConflictException("The appointment could not be rescheduled because of a scheduling conflict.");
        }
    }

    public async Task<AppointmentResponse?> CancelAsync(int id, CancellationToken ct = default)
    {
        var appointment = await _db.Appointments.Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d.User)
            .FirstOrDefaultAsync(a => a.AppointmentId == id, ct);
        if (appointment is null) return null;
        if (appointment.Status != AppointmentStatus.Booked)
            throw new AppointmentConflictException("Only booked appointments can be cancelled.");
        await EnsureNoActiveVisitAsync(id, ct);

        appointment.Status = AppointmentStatus.Cancelled;
        await _db.SaveChangesAsync(ct);
        await SyncDeleteAsync(appointment, ct);
        return ToResponse(appointment);
    }

    public async Task<AppointmentResponse?> UpdateStatusAsync(int id, UpdateAppointmentStatusRequest request, CancellationToken ct = default)
    {
        var appointment = await _db.Appointments.Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d.User)
            .FirstOrDefaultAsync(a => a.AppointmentId == id, ct);
        if (appointment is null) return null;
        if (request.Status is not AppointmentStatus.Completed and not AppointmentStatus.NoShow)
            throw new AppointmentConflictException("Status must be Completed or NoShow.");
        if (appointment.Status != AppointmentStatus.Booked)
            throw new AppointmentConflictException("Only booked appointments can change status.");
        if (ToUtc(DateTime.UtcNow) < appointment.StartTime)
            throw new AppointmentConflictException("The appointment cannot be completed or marked as no-show before its start time.");

        if (request.Status == AppointmentStatus.NoShow)
            await EnsureNoActiveVisitAsync(id, ct);

        appointment.Status = request.Status;
        await _db.SaveChangesAsync(ct);
        return ToResponse(appointment);
    }

    public async Task<AppointmentResponse?> ReSyncAsync(int id, CancellationToken ct = default)
    {
        var appointment = await _db.Appointments.Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d.User)
            .FirstOrDefaultAsync(a => a.AppointmentId == id, ct);
        if (appointment is null) return null;
        if (string.IsNullOrWhiteSpace(appointment.Doctor.CalendarId))
            throw Invalid("CalendarId", "The doctor does not have a calendar configured.");
        // A cancelled appointment must never get its event back.
        if (appointment.Status == AppointmentStatus.Cancelled)
            await SyncDeleteAsync(appointment, ct);
        else
            await SyncUpdateAsync(appointment, ct);
        await _db.Entry(appointment).ReloadAsync(ct);
        return ToResponse(appointment);
    }

    public async Task<List<AvailabilitySlotResponse>> GetAvailabilityAsync(
        int doctorId,
        DateOnly date,
        int? durationMinutes = null,
        CancellationToken ct = default)
    {
        var doctor = await _db.Doctors.Include(d => d.User).AsNoTracking()
            .FirstOrDefaultAsync(d => d.DoctorId == doctorId, ct)
            ?? throw Invalid("DoctorId", "Doctor not found.");

        var localZone = GetTimeZone();
        var startTime = TimeSpan.Parse(_options.WorkingHoursStart);
        var endTime = TimeSpan.Parse(_options.WorkingHoursEnd);
        var localDate = date.ToDateTime(TimeOnly.MinValue);
        var unspecified = DateTime.SpecifyKind(localDate.Add(startTime), DateTimeKind.Unspecified);
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(unspecified, localZone);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localDate.Add(endTime), DateTimeKind.Unspecified), localZone);
        if (!IsWorkingDay(localDate.DayOfWeek)) return [];

        var slotLength = _options.SlotLengthMinutes > 0 ? _options.SlotLengthMinutes : 15;
        var duration = durationMinutes ?? slotLength;
        ValidateDuration(duration);
        var booked = await _db.Appointments.AsNoTracking()
            .Where(a => a.DoctorId == doctorId && a.Status == AppointmentStatus.Booked
                        && a.StartTime < endUtc && a.EndTime > startUtc)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        var slots = new List<AvailabilitySlotResponse>();
        for (var start = startUtc; start.AddMinutes(duration) <= endUtc; start = start.AddMinutes(slotLength))
        {
            var end = start.AddMinutes(duration);
            if (start <= now) continue;
            if (booked.Any(a => a.StartTime < end && start < a.EndTime)) continue;
            slots.Add(new AvailabilitySlotResponse { Start = start, End = end });
        }
        return slots;
    }

    private async Task ValidateScheduleAsync(DateTime startUtc, int duration, CancellationToken ct)
    {
        if (startUtc <= DateTime.UtcNow)
            throw Invalid("StartTime", "Start time must be in the future.");
        if (duration < 15 || duration > 120 || duration % 15 != 0)
            throw Invalid("DurationMinutes", "Duration must be 15-120 minutes in 15-minute increments.");

        var zone = GetTimeZone();
        var local = TimeZoneInfo.ConvertTimeFromUtc(startUtc, zone);
        if (!IsWorkingDay(local.DayOfWeek))
            throw Invalid("StartTime", "Appointments cannot be booked on a non-working day.");
        var start = local.TimeOfDay;
        var end = start.Add(TimeSpan.FromMinutes(duration));
        var workStart = TimeSpan.Parse(_options.WorkingHoursStart);
        var workEnd = TimeSpan.Parse(_options.WorkingHoursEnd);
        if (start < workStart || end > workEnd)
            throw Invalid("StartTime", "Appointment is outside working hours.");
        var offsetFromStart = start - workStart;
        var slotLength = _options.SlotLengthMinutes > 0 ? _options.SlotLengthMinutes : 15;
        if (slotLength <= 0 || offsetFromStart.Ticks % TimeSpan.FromMinutes(slotLength).Ticks != 0)
            throw Invalid("StartTime", "Start time must align to the scheduling slot grid.");
    }

    private async Task EnsureNoConflictsAsync(int patientId, int doctorId, DateTime start, DateTime end, int? excludeId, CancellationToken ct)
    {
        var doctorConflict = await _db.Appointments.AsNoTracking()
            .Where(a => a.AppointmentId != excludeId && a.DoctorId == doctorId && a.Status == AppointmentStatus.Booked
                        && a.StartTime < end && start < a.EndTime)
            .AnyAsync(ct);
        if (doctorConflict) throw new AppointmentConflictException("The doctor already has an overlapping appointment.");

        var patientConflict = await _db.Appointments.AsNoTracking()
            .Where(a => a.AppointmentId != excludeId && a.PatientId == patientId && a.Status == AppointmentStatus.Booked
                        && a.StartTime < end && start < a.EndTime)
            .AnyAsync(ct);
        if (patientConflict) throw new AppointmentConflictException("The patient already has an overlapping appointment.");
    }

    private async Task EnsureDailyAppointmentLimitAsync(
        int patientId,
        int doctorId,
        DateTime startUtc,
        int? excludeId,
        CancellationToken ct)
    {
        var zone = GetTimeZone();
        var localDate = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(startUtc, DateTimeKind.Utc), zone).Date;
        var localStart = DateTime.SpecifyKind(localDate, DateTimeKind.Unspecified);
        var utcStart = TimeZoneInfo.ConvertTimeToUtc(localStart, zone);
        var utcEnd = TimeZoneInfo.ConvertTimeToUtc(localStart.AddDays(1), zone);

        var appointments = await _db.Appointments.AsNoTracking()
            .Where(appointment =>
                appointment.PatientId == patientId &&
                appointment.Status == AppointmentStatus.Booked &&
                appointment.StartTime >= utcStart &&
                appointment.StartTime < utcEnd &&
                (excludeId == null || appointment.AppointmentId != excludeId.Value))
            .Select(appointment => new { appointment.AppointmentId, appointment.DoctorId })
            .ToListAsync(ct);

        if (appointments.Count >= 2)
        {
            throw new AppointmentConflictException(
                "A patient may have at most two booked appointments per Cairo day.");
        }

        if (appointments.Any(appointment => appointment.DoctorId == doctorId))
        {
            throw new AppointmentConflictException(
                "A patient's booked appointments on the same Cairo day must be with different doctors.");
        }
    }

    private async Task SyncCreateAsync(Appointment appointment, string patientName, Doctor doctor, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(doctor.CalendarId))
        {
            appointment.CalendarSyncStatus = CalendarSyncStatus.NotSynced;
            appointment.CalendarSyncError = null;
            await _db.SaveChangesAsync(ct);
            return;
        }
        var title = $"Appointment - {patientName}";
        var result = await CalendarWithRetryAsync(token =>
            _calendar.CreateEventAsync(doctor.CalendarId, title, appointment.StartTime, appointment.EndTime, token), ct);
        ApplyCalendarResult(appointment, result);
        await _db.SaveChangesAsync(ct);
    }

    private async Task SyncDeleteAsync(Appointment appointment, CancellationToken ct)
    {
        var calendarId = appointment.Doctor?.CalendarId;
        if (!string.IsNullOrWhiteSpace(appointment.GoogleEventId))
        {
            if (string.IsNullOrWhiteSpace(calendarId)) return;
            var eventId = appointment.GoogleEventId;
            var result = await CalendarWithRetryAsync(token => _calendar.DeleteEventAsync(calendarId, eventId, token), ct);
            if (!result.Success)
            {
                appointment.CalendarSyncStatus = CalendarSyncStatus.Failed;
                appointment.CalendarSyncError = "Calendar cancellation failed.";
                await _db.SaveChangesAsync(ct);
                return;
            }
            appointment.GoogleEventId = null;
            appointment.CalendarSyncStatus = CalendarSyncStatus.Synced;
        }
        else
        {
            // no event was ever created: nothing to delete
            appointment.CalendarSyncStatus = CalendarSyncStatus.NotSynced;
        }
        appointment.CalendarSyncError = null;
        await _db.SaveChangesAsync(ct);
    }

    private async Task EnsureNoActiveVisitAsync(int appointmentId, CancellationToken ct)
    {
        if (await _db.Visits.AnyAsync(v => v.AppointmentId == appointmentId && v.Status != VisitStatus.Cancelled, ct))
            throw new AppointmentConflictException("This appointment already has a visit and can no longer be changed.");
    }

    private async Task AttachVisitIdsAsync(IReadOnlyCollection<AppointmentResponse> responses, CancellationToken ct)
    {
        var ids = responses.Select(r => r.AppointmentId).ToList();
        var visits = await _db.Visits.AsNoTracking()
            .Where(v => v.AppointmentId != null && ids.Contains(v.AppointmentId.Value)
                        && v.Status != VisitStatus.Cancelled
                        && !_db.Visits.Any(newer => newer.PreviousVisitId == v.VisitId))
            .Select(v => new { AppointmentId = v.AppointmentId!.Value, v.VisitId })
            .ToListAsync(ct);
        foreach (var response in responses)
            response.VisitId = visits.FirstOrDefault(v => v.AppointmentId == response.AppointmentId)?.VisitId;
    }

    private static bool IsWriteConflict(Exception exception)
    {
        for (Exception? e = exception; e is not null; e = e.InnerException)
        {
            // 40001 = PostgreSQL serialization failure (two bookings at the same moment)
            if (e is DbUpdateException || e is DbException { SqlState: "40001" }) return true;
        }
        return false;
    }

    private async Task SyncUpdateAsync(Appointment appointment, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(appointment.Doctor.CalendarId))
        {
            appointment.CalendarSyncStatus = CalendarSyncStatus.NotSynced;
            appointment.CalendarSyncError = null;
            await _db.SaveChangesAsync(ct);
            return;
        }
        var title = $"Appointment - {appointment.Patient.FullName}";
        CalendarResult result;
        if (!string.IsNullOrWhiteSpace(appointment.GoogleEventId))
        {
            result = await CalendarWithRetryAsync(token =>
                _calendar.UpdateEventAsync(appointment.Doctor.CalendarId!, appointment.GoogleEventId!, title, appointment.StartTime, appointment.EndTime, token), ct);
        }
        else
        {
            result = await CalendarWithRetryAsync(token =>
                _calendar.CreateEventAsync(appointment.Doctor.CalendarId!, title, appointment.StartTime, appointment.EndTime, token), ct);
        }
        ApplyCalendarResult(appointment, result);
        await _db.SaveChangesAsync(ct);
    }

    // Two attempts, 10 seconds each.
    private async Task<CalendarResult> CalendarWithRetryAsync(
        Func<CancellationToken, Task<CalendarResult>> action, CancellationToken ct)
    {
        var last = CalendarResult.Fail("Calendar service unavailable.");
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                last = await action(timeout.Token);
                if (last.Success) return last;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Calendar operation failed on attempt {Attempt}.", attempt);
            }
        }
        return last;
    }

    private static void ApplyCalendarResult(Appointment appointment, CalendarResult result)
    {
        if (result.Success)
        {
            if (!string.IsNullOrWhiteSpace(result.EventId)) appointment.GoogleEventId = result.EventId;
            appointment.CalendarSyncStatus = CalendarSyncStatus.Synced;
            appointment.CalendarSyncError = null;
        }
        else
        {
            appointment.CalendarSyncStatus = CalendarSyncStatus.Failed;
            appointment.CalendarSyncError = "Calendar synchronization failed.";
        }
    }

    private void ValidateDuration(int duration)
    {
        if (duration < 15 || duration > 120 || duration % 15 != 0)
            throw Invalid("DurationMinutes", "Duration must be 15-120 minutes in 15-minute increments.");
    }

    private bool IsWorkingDay(DayOfWeek day)
        => _options.WorkingDays.Any(value => Enum.TryParse<DayOfWeek>(value, true, out var parsed) && parsed == day);

    private TimeZoneInfo GetTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(_options.TimeZone); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    }

    private static DateTime ToUtc(DateTime value)
        => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AppointmentValidationException Invalid(string field, string message)
        => new(new Dictionary<string, string[]> { [field] = [message] });

    private static AppointmentResponse ToResponse(Appointment appointment) => new()
    {
        AppointmentId = appointment.AppointmentId,
        PatientId = appointment.PatientId,
        PatientName = appointment.Patient?.FullName ?? string.Empty,
        DoctorId = appointment.DoctorId,
        DoctorName = appointment.Doctor?.User?.FullName ?? string.Empty,
        Specialty = appointment.Doctor?.Specialty ?? string.Empty,
        StartTime = ToUtc(appointment.StartTime),
        EndTime = ToUtc(appointment.EndTime),
        Status = appointment.Status,
        Notes = appointment.Notes,
        CalendarSyncStatus = appointment.CalendarSyncStatus,
        CalendarSyncError = appointment.CalendarSyncError,
        CreatedAt = ToUtc(appointment.CreatedAt)
    };
}
