using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using DentalClinic.Web.Services.Calendar;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DentalClinic.Tests;

public sealed class AppointmentTests
{
    [Fact]
    public void AppointmentEnumsSerializeAsStringsAndAcceptStringStatusRequests()
    {
        var responseJson = JsonSerializer.Serialize(
            new AppointmentResponse
            {
                Status = AppointmentStatus.Booked,
                CalendarSyncStatus = CalendarSyncStatus.Failed
            },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Contains("\"status\":\"Booked\"", responseJson);
        Assert.Contains("\"calendarSyncStatus\":\"Failed\"", responseJson);
        Assert.Equal(
            AppointmentStatus.Completed,
            JsonSerializer.Deserialize<UpdateAppointmentStatusRequest>(
                "{\"status\":\"Completed\"}",
                new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Status);
    }

    [Fact]
    public async Task AdjacentSlotsAreAllowedAndOverlapIsRejected()
    {
        await using var db = await CreateDbAsync();
        var (patient, doctor) = await SeedEntitiesAsync(db);
        var service = CreateService(db);
        var start = FutureWorkingTime();

        var first = await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = patient.PatientId, DoctorId = doctor.DoctorId,
            StartTime = start, DurationMinutes = 30
        });
        Assert.Equal(AppointmentStatus.Booked, first.Status);

        var adjacent = await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = patient.PatientId, DoctorId = doctor.DoctorId,
            StartTime = start.AddMinutes(30), DurationMinutes = 30
        });
        Assert.Equal(AppointmentStatus.Booked, adjacent.Status);

        await Assert.ThrowsAsync<AppointmentConflictException>(() =>
            service.BookAsync(new BookAppointmentRequest
            {
                PatientId = patient.PatientId, DoctorId = doctor.DoctorId,
                StartTime = start, DurationMinutes = 45
            }));
    }

    [Fact]
    public async Task PatientCannotDoubleBookAnotherDoctor()
    {
        await using var db = await CreateDbAsync();
        var (patient, doctor) = await SeedEntitiesAsync(db);
        var secondDoctor = new Doctor { User = new User { FullName = "Second", Email = "second@test.local", Role = Role.Doctor, IsActive = true, PasswordHash = "x" }, Specialty = "General" };
        db.Doctors.Add(secondDoctor);
        await db.SaveChangesAsync();
        var service = CreateService(db);
        var start = FutureWorkingTime();

        await service.BookAsync(new BookAppointmentRequest { PatientId = patient.PatientId, DoctorId = doctor.DoctorId, StartTime = start, DurationMinutes = 45 });
        await Assert.ThrowsAsync<AppointmentConflictException>(() =>
            service.BookAsync(new BookAppointmentRequest
            {
                PatientId = patient.PatientId,
                DoctorId = secondDoctor.DoctorId,
                StartTime = start.AddMinutes(30),
                DurationMinutes = 30
            }));
    }

    [Fact]
    public async Task PatientAppointmentHistoryReturnsOnlyThatPatientsAppointments()
    {
        await using var db = await CreateDbAsync();
        var (patient, doctor) = await SeedEntitiesAsync(db);
        var otherPatient = new Patient
        {
            FullName = "Other Patient",
            DateOfBirth = new DateOnly(1985, 5, 5),
            Gender = "Other",
            Phone = "555",
            Email = $"other-{Guid.NewGuid():N}@test.local"
        };
        db.Patients.Add(otherPatient);
        await db.SaveChangesAsync();

        var service = CreateService(db);
        var start = FutureWorkingTime();
        await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = patient.PatientId,
            DoctorId = doctor.DoctorId,
            StartTime = start,
            DurationMinutes = 30
        });
        await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = otherPatient.PatientId,
            DoctorId = doctor.DoctorId,
            StartTime = start.AddHours(1),
            DurationMinutes = 30
        });

        var appointments = await service.GetByPatientAsync(patient.PatientId, CancellationToken.None);

        var appointment = Assert.Single(appointments);
        Assert.Equal(patient.PatientId, appointment.PatientId);
        Assert.Equal("Test Patient", appointment.PatientName);
        Assert.Equal("Dr Test", appointment.DoctorName);
    }

    [Fact]
    public async Task PastAndOutsideHoursAreRejected()
    {
        await using var db = await CreateDbAsync();
        var (patient, doctor) = await SeedEntitiesAsync(db);
        var service = CreateService(db);

        await Assert.ThrowsAsync<AppointmentValidationException>(() =>
            service.BookAsync(new BookAppointmentRequest { PatientId = patient.PatientId, DoctorId = doctor.DoctorId, StartTime = DateTime.UtcNow.AddDays(-1), DurationMinutes = 30 }));
        await Assert.ThrowsAsync<AppointmentValidationException>(() =>
            service.BookAsync(new BookAppointmentRequest { PatientId = patient.PatientId, DoctorId = doctor.DoctorId, StartTime = FutureWorkingTime().AddHours(10), DurationMinutes = 30 }));
    }

    [Fact]
    public async Task RescheduleCancelAndCalendarFailureRemainSuccessful()
    {
        await using var db = await CreateDbAsync();
        var (patient, doctor) = await SeedEntitiesAsync(db);
        var fake = new FakeCalendarService();
        var service = CreateService(db, fake);
        var start = FutureWorkingTime();
        var booked = await service.BookAsync(new BookAppointmentRequest { PatientId = patient.PatientId, DoctorId = doctor.DoctorId, StartTime = start, DurationMinutes = 30 });

        fake.SetFailureMode(true);
        var rescheduled = await service.RescheduleAsync(booked.AppointmentId,
            new RescheduleRequest { StartTime = start.AddHours(1), DurationMinutes = 30 });
        Assert.NotNull(rescheduled);
        Assert.Equal(CalendarSyncStatus.Failed, rescheduled!.CalendarSyncStatus);

        var cancelled = await service.CancelAsync(booked.AppointmentId);
        Assert.Equal(AppointmentStatus.Cancelled, cancelled!.Status);
    }

    [Fact]
    public async Task InvalidStatusTransitionIsConflict()
    {
        await using var db = await CreateDbAsync();
        var (patient, doctor) = await SeedEntitiesAsync(db);
        var service = CreateService(db);
        var booked = await service.BookAsync(new BookAppointmentRequest { PatientId = patient.PatientId, DoctorId = doctor.DoctorId, StartTime = FutureWorkingTime(), DurationMinutes = 30 });

        await Assert.ThrowsAsync<AppointmentConflictException>(() =>
            service.UpdateStatusAsync(booked.AppointmentId, new UpdateAppointmentStatusRequest { Status = AppointmentStatus.Cancelled }));
    }

    private static async Task<ApplicationDbContext> CreateDbAsync()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    private static async Task<(Patient Patient, Doctor Doctor)> SeedEntitiesAsync(ApplicationDbContext db)
    {
        var patient = new Patient { FullName = "Test Patient", DateOfBirth = new DateOnly(1990, 1, 1), Gender = "Other", Phone = "555", Email = $"patient-{Guid.NewGuid():N}@test.local" };
        var doctorUser = new User { FullName = "Dr Test", Email = $"doctor-{Guid.NewGuid():N}@test.local", Role = Role.Doctor, IsActive = true, PasswordHash = "x" };
        var doctor = new Doctor { User = doctorUser, Specialty = "General", CalendarId = "doctor-calendar" };
        db.Patients.Add(patient);
        db.Doctors.Add(doctor);
        await db.SaveChangesAsync();
        return (patient, doctor);
    }

    private static AppointmentService CreateService(ApplicationDbContext db, ICalendarService? calendar = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Scheduling:WorkingHoursStart"] = "09:00",
            ["Scheduling:WorkingHoursEnd"] = "17:00",
            ["Scheduling:SlotLengthMinutes"] = "30",
            ["Scheduling:WorkingDays:0"] = "Saturday",
            ["Scheduling:WorkingDays:1"] = "Sunday",
            ["Scheduling:WorkingDays:2"] = "Monday",
            ["Scheduling:WorkingDays:3"] = "Tuesday",
            ["Scheduling:WorkingDays:4"] = "Wednesday",
            ["Scheduling:WorkingDays:5"] = "Thursday",
            ["Scheduling:TimeZone"] = "UTC"
        }).Build();
        return new AppointmentService(db, calendar ?? new FakeCalendarService(), config, NullLogger<AppointmentService>.Instance);
    }

    private static DateTime FutureWorkingTime()
    {
        var date = DateTime.UtcNow.Date.AddDays(7);
        while (date.DayOfWeek is DayOfWeek.Friday) date = date.AddDays(1);
        return date.AddHours(10);
    }
}
