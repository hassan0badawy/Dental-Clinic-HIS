using System.Security.Claims;
using DentalClinic.Web.Controllers;
using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using DentalClinic.Web.Services.Calendar;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DentalClinic.Tests;

public class DoctorAccessTests
{
    private sealed class StubWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "DentalClinic.Web";
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed class StubCalendarService : ICalendarService
    {
        public Task<CalendarResult> CreateEventAsync(string calendarId, string title, DateTime startUtc, DateTime endUtc, CancellationToken ct = default)
            => Task.FromResult(CalendarResult.Ok("evt-1"));
        public Task<CalendarResult> UpdateEventAsync(string calendarId, string eventId, string title, DateTime startUtc, DateTime endUtc, CancellationToken ct = default)
            => Task.FromResult(CalendarResult.Ok(eventId));
        public Task<CalendarResult> DeleteEventAsync(string calendarId, string eventId, CancellationToken ct = default)
            => Task.FromResult(CalendarResult.Ok(eventId));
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

    private static ClaimsPrincipal DoctorPrincipal(int userId) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, "Doctor")
        ], "TestAuth"));

    private static async Task<(Doctor Doc1, Doctor Doc2, Patient Patient)> SeedAsync(ApplicationDbContext db)
    {
        var u1 = new User { FullName = "Dr One", Email = $"d1-{Guid.NewGuid():N}@test.local", Role = Role.Doctor, IsActive = true, PasswordHash = "x" };
        var u2 = new User { FullName = "Dr Two", Email = $"d2-{Guid.NewGuid():N}@test.local", Role = Role.Doctor, IsActive = true, PasswordHash = "x" };
        var d1 = new Doctor { User = u1, Specialty = "General" };
        var d2 = new Doctor { User = u2, Specialty = "Ortho" };
        var patient = new Patient
        {
            FullName = "Jane Doe",
            DateOfBirth = new DateOnly(1992, 5, 10),
            Gender = "Female",
            Phone = "01000000001",
            Email = $"p-{Guid.NewGuid():N}@test.local"
        };
        db.Doctors.AddRange(d1, d2);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();
        return (d1, d2, patient);
    }

    [Fact]
    public async Task CanAccessPatientAsync_RespectsUnlockRules()
    {
        await using var db = await CreateDbAsync();
        var (d1, d2, patient) = await SeedAsync(db);
        var access = new DoctorPatientAccessService(db);
        var principal = DoctorPrincipal(d1.UserId);

        // Locked initially
        Assert.False(await access.CanAccessPatientAsync(principal, patient.PatientId, CancellationToken.None));

        // Cancelled and NoShow appointments do NOT unlock
        db.Appointments.AddRange(
            new Appointment
            {
                PatientId = patient.PatientId,
                DoctorId = d1.DoctorId,
                StartTime = DateTime.UtcNow.AddDays(-2),
                EndTime = DateTime.UtcNow.AddDays(-2).AddMinutes(30),
                Status = AppointmentStatus.Cancelled
            },
            new Appointment
            {
                PatientId = patient.PatientId,
                DoctorId = d1.DoctorId,
                StartTime = DateTime.UtcNow.AddDays(-1),
                EndTime = DateTime.UtcNow.AddDays(-1).AddMinutes(30),
                Status = AppointmentStatus.NoShow
            });
        await db.SaveChangesAsync();
        Assert.False(await access.CanAccessPatientAsync(principal, patient.PatientId, CancellationToken.None));

        // Appointment with another doctor does NOT unlock d1
        db.Appointments.Add(new Appointment
        {
            PatientId = patient.PatientId,
            DoctorId = d2.DoctorId,
            StartTime = DateTime.UtcNow.AddHours(2),
            EndTime = DateTime.UtcNow.AddHours(2).AddMinutes(30),
            Status = AppointmentStatus.Booked
        });
        await db.SaveChangesAsync();
        Assert.False(await access.CanAccessPatientAsync(principal, patient.PatientId, CancellationToken.None));

        // Completed appointment with d1 DOES unlock
        db.Appointments.Add(new Appointment
        {
            PatientId = patient.PatientId,
            DoctorId = d1.DoctorId,
            StartTime = DateTime.UtcNow.AddDays(-3),
            EndTime = DateTime.UtcNow.AddDays(-3).AddMinutes(30),
            Status = AppointmentStatus.Completed
        });
        await db.SaveChangesAsync();
        Assert.True(await access.CanAccessPatientAsync(principal, patient.PatientId, CancellationToken.None));
    }

    [Fact]
    public async Task GetProfile_LockedReturnsCanAccessRecordFalse_UnlockedIncludesOtherDoctorsRecords()
    {
        await using var db = await CreateDbAsync();
        var (d1, d2, patient) = await SeedAsync(db);
        // Add a visit and appointment for d2
        db.Appointments.Add(new Appointment
        {
            PatientId = patient.PatientId,
            DoctorId = d2.DoctorId,
            StartTime = DateTime.UtcNow.AddDays(-1),
            EndTime = DateTime.UtcNow.AddDays(-1).AddMinutes(30),
            Status = AppointmentStatus.Completed
        });
        db.Visits.Add(new Visit
        {
            PatientId = patient.PatientId,
            DoctorId = d2.DoctorId,
            VisitSource = VisitSource.WalkIn,
            VisitType = VisitType.Consultation,
            Status = VisitStatus.Completed,
            VisitDate = DateTime.UtcNow.AddDays(-1),
            Diagnosis = "Caries"
        });
        await db.SaveChangesAsync();

        var access = new DoctorPatientAccessService(db);
        var env = new StubWebHostEnvironment();
        var photoStorage = new PhotoStorageService(env);
        var fileService = new FileService(db, env, NullLogger<FileService>.Instance);
        var patientMgmt = new PatientManagementService(db, photoStorage, fileService);
        var patientReg = new PatientRegistrationService(db, photoStorage);
        var visitService = new VisitService(db);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        var apptService = new AppointmentService(db, new StubCalendarService(), config, NullLogger<AppointmentService>.Instance);

        var controller = new PatientsController(patientReg, patientMgmt, access)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = DoctorPrincipal(d1.UserId) }
            }
        };

        // Locked: 200 OK with CanAccessRecord = false and empty collections
        var lockedRes = await controller.GetProfile(patient.PatientId, visitService, apptService, fileService, CancellationToken.None);
        var lockedOk = Assert.IsType<OkObjectResult>(lockedRes.Result);
        var lockedProfile = Assert.IsType<PatientProfileResponse>(lockedOk.Value);
        Assert.False(lockedProfile.CanAccessRecord);
        Assert.Empty(lockedProfile.Appointments);
        Assert.Empty(lockedProfile.Visits);
        Assert.Empty(lockedProfile.Files);

        // Unlock d1 via Booked appointment
        db.Appointments.Add(new Appointment
        {
            PatientId = patient.PatientId,
            DoctorId = d1.DoctorId,
            StartTime = DateTime.UtcNow.AddHours(3),
            EndTime = DateTime.UtcNow.AddHours(3).AddMinutes(30),
            Status = AppointmentStatus.Booked
        });
        await db.SaveChangesAsync();

        var unlockedRes = await controller.GetProfile(patient.PatientId, visitService, apptService, fileService, CancellationToken.None);
        var unlockedOk = Assert.IsType<OkObjectResult>(unlockedRes.Result);
        var unlockedProfile = Assert.IsType<PatientProfileResponse>(unlockedOk.Value);
        Assert.True(unlockedProfile.CanAccessRecord);
        Assert.Equal(2, unlockedProfile.Appointments.Count);
        Assert.Single(unlockedProfile.Visits);
    }

    [Fact]
    public async Task VisitsController_DoctorCanReadOtherDoctorsVisitWhenUnlocked_CannotEditIt()
    {
        await using var db = await CreateDbAsync();
        var (d1, d2, patient) = await SeedAsync(db);
        var d2Visit = new Visit
        {
            PatientId = patient.PatientId,
            DoctorId = d2.DoctorId,
            VisitSource = VisitSource.WalkIn,
            VisitType = VisitType.Consultation,
            Status = VisitStatus.InProgress,
            VisitDate = DateTime.UtcNow.AddHours(-2),
            Diagnosis = "Initial"
        };
        db.Visits.Add(d2Visit);
        await db.SaveChangesAsync();

        var visitsController = new VisitsController(new VisitService(db), new DoctorPatientAccessService(db))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = DoctorPrincipal(d1.UserId) }
            }
        };

        // Locked patient -> 403 on GetById
        var lockedGet = await visitsController.GetById(d2Visit.VisitId, CancellationToken.None);
        Assert.IsType<ForbidResult>(lockedGet.Result);

        // Unlock d1 with a Booked appointment
        db.Appointments.Add(new Appointment
        {
            PatientId = patient.PatientId,
            DoctorId = d1.DoctorId,
            StartTime = DateTime.UtcNow.AddHours(1),
            EndTime = DateTime.UtcNow.AddHours(1).AddMinutes(30),
            Status = AppointmentStatus.Booked
        });
        await db.SaveChangesAsync();

        // Unlocked -> d1 CAN read d2's visit
        var unlockedGet = await visitsController.GetById(d2Visit.VisitId, CancellationToken.None);
        Assert.IsType<OkObjectResult>(unlockedGet.Result);

        // Unlocked -> d1 CANNOT edit, amend, or change status of d2's visit (403)
        var updateRes = await visitsController.Update(d2Visit.VisitId, new UpdateVisitRequest
        {
            DoctorId = d1.DoctorId,
            VisitType = VisitType.Consultation,
            VisitDate = DateTime.UtcNow
        }, CancellationToken.None);
        var updateObj = Assert.IsType<ObjectResult>(updateRes);
        Assert.Equal(StatusCodes.Status403Forbidden, updateObj.StatusCode);

        var statusRes = await visitsController.UpdateStatus(d2Visit.VisitId, new UpdateVisitStatusRequest { Status = VisitStatus.Completed }, CancellationToken.None);
        var statusObj = Assert.IsType<ObjectResult>(statusRes);
        Assert.Equal(StatusCodes.Status403Forbidden, statusObj.StatusCode);
    }

    [Fact]
    public void AppointmentsController_RescheduleAndCancelAreStaffOnly()
    {
        var type = typeof(AppointmentsController);
        var rescheduleAuth = (AuthorizeAttribute)Attribute.GetCustomAttribute(
            type.GetMethod(nameof(AppointmentsController.Reschedule))!, typeof(AuthorizeAttribute))!;
        var cancelAuth = (AuthorizeAttribute)Attribute.GetCustomAttribute(
            type.GetMethod(nameof(AppointmentsController.Cancel))!, typeof(AuthorizeAttribute))!;

        Assert.Equal("Staff", rescheduleAuth.Roles);
        Assert.Equal("Staff", cancelAuth.Roles);
    }
}
