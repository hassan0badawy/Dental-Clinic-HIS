using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using DentalClinic.Web.Services.Calendar;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DentalClinic.Tests;

public sealed class VisitSourceTests
{
    [Fact]
    public async Task WalkInNeedsNoAppointment_ScheduledRequiresOne()
    {
        await using var s = await Setup.CreateAsync();

        var walkIn = await s.Visits.CreateAsync(s.Request(null));
        Assert.Equal(VisitSource.WalkIn, walkIn.VisitSource);
        Assert.Null(walkIn.AppointmentId);

        var bad = s.Request(null);
        bad.VisitSource = VisitSource.Scheduled;
        await Assert.ThrowsAsync<VisitValidationException>(() => s.Visits.CreateAsync(bad));
    }

    [Fact]
    public async Task ScheduledVisit_IsUniqueAndCompletesAppointment()
    {
        await using var s = await Setup.CreateAsync();
        var appointment = await s.BookAsync();

        var wrongDoctor = s.Request(appointment.AppointmentId);
        wrongDoctor.DoctorId += 1000;
        await Assert.ThrowsAsync<VisitValidationException>(() => s.Visits.CreateAsync(wrongDoctor));

        var visit = await s.Visits.CreateAsync(s.Request(appointment.AppointmentId));
        Assert.Equal(VisitSource.Scheduled, visit.VisitSource);
        await Assert.ThrowsAsync<VisitValidationException>(() => s.Visits.CreateAsync(s.Request(appointment.AppointmentId)));
        await Assert.ThrowsAsync<AppointmentConflictException>(() => s.Appointments.CancelAsync(appointment.AppointmentId));

        await s.Visits.UpdateStatusAsync(visit.VisitId, VisitStatus.Completed);
        var updated = await s.Appointments.GetByIdAsync(appointment.AppointmentId, default);
        Assert.Equal(AppointmentStatus.Completed, updated!.Status);
        Assert.Equal(visit.VisitId, updated.VisitId);
    }

    [Fact]
    public async Task CancelledAppointment_CannotStartVisit_AndResyncDoesNotRecreateEvent()
    {
        await using var s = await Setup.CreateAsync();
        var appointment = await s.BookAsync();

        s.Calendar.SetFailureMode(true);
        var failed = await s.Appointments.CancelAsync(appointment.AppointmentId);
        Assert.Equal(CalendarSyncStatus.Failed, failed!.CalendarSyncStatus);

        s.Calendar.SetFailureMode(false);
        var retried = await s.Appointments.ReSyncAsync(appointment.AppointmentId);
        Assert.Equal(CalendarSyncStatus.Synced, retried!.CalendarSyncStatus);
        Assert.Null((await s.Db.Appointments.AsNoTracking().SingleAsync()).GoogleEventId);

        await Assert.ThrowsAsync<VisitValidationException>(() => s.Visits.CreateAsync(s.Request(appointment.AppointmentId)));
    }

    private sealed class Setup : IAsyncDisposable
    {
        public required SqliteConnection Connection { get; init; }
        public required ApplicationDbContext Db { get; init; }
        public required VisitService Visits { get; init; }
        public required AppointmentService Appointments { get; init; }
        public required FakeCalendarService Calendar { get; init; }
        public required int PatientId { get; init; }
        public required int DoctorId { get; init; }

        public static async Task<Setup> CreateAsync()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
            await db.Database.EnsureCreatedAsync();

            var patient = new Patient { FullName = "P", DateOfBirth = new DateOnly(1990, 1, 1), Gender = "Other", Phone = "555" };
            var doctor = new Doctor
            {
                Specialty = "General",
                CalendarId = "cal",
                User = new User { FullName = "Dr", Email = "dr@test.local", Role = Role.Doctor, IsActive = true, PasswordHash = "x" }
            };
            db.AddRange(patient, doctor);
            await db.SaveChangesAsync();

            var calendar = new FakeCalendarService();
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Scheduling:TimeZone"] = "UTC"
            }).Build();

            return new Setup
            {
                Connection = connection,
                Db = db,
                Calendar = calendar,
                Visits = new VisitService(db),
                Appointments = new AppointmentService(db, calendar, config, NullLogger<AppointmentService>.Instance),
                PatientId = patient.PatientId,
                DoctorId = doctor.DoctorId
            };
        }

        public Task<AppointmentResponse> BookAsync()
        {
            var date = DateTime.UtcNow.Date.AddDays(7);
            if (date.DayOfWeek == DayOfWeek.Friday) date = date.AddDays(1);
            return Appointments.BookAsync(new BookAppointmentRequest
            {
                PatientId = PatientId, DoctorId = DoctorId, StartTime = date.AddHours(10), DurationMinutes = 30
            });
        }

        public CreateVisitRequest Request(int? appointmentId) => new()
        {
            PatientId = PatientId, DoctorId = DoctorId, AppointmentId = appointmentId, VisitType = VisitType.Consultation
        };

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }
}
