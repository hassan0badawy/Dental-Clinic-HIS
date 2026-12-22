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

public class StaffRoleTests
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

    private static ClaimsPrincipal StaffPrincipal(int userId = 999) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, "Staff")
        ], "TestAuth"));

    [Fact]
    public async Task FollowUps_RespectsBookedCancelledAndAmendedCases()
    {
        await using var db = await CreateDbAsync();
        var docUser = new User { FullName = "Dr Sara", Email = $"sara-{Guid.NewGuid():N}@test.local", Role = Role.Doctor, IsActive = true, PasswordHash = "x" };
        var doc = new Doctor { User = docUser, Specialty = "General" };
        var pPending = new Patient { FullName = "P Pending", DateOfBirth = new DateOnly(1990, 1, 1), Gender = "Female", Phone = "01000000101", Email = "p1@test.local" };
        var pBooked = new Patient { FullName = "P Booked", DateOfBirth = new DateOnly(1991, 2, 2), Gender = "Male", Phone = "01000000102", Email = "p2@test.local" };
        var pAmended = new Patient { FullName = "P Amended", DateOfBirth = new DateOnly(1992, 3, 3), Gender = "Female", Phone = "01000000103", Email = "p3@test.local" };
        db.Doctors.Add(doc);
        db.Patients.AddRange(pPending, pBooked, pAmended);
        await db.SaveChangesAsync();

        var visitTime = DateTime.UtcNow.AddDays(-2);

        // 1) Completed visit with FollowUpDate + only a Cancelled subsequent appointment => STILL PENDING
        var vPending = new Visit
        {
            PatientId = pPending.PatientId,
            DoctorId = doc.DoctorId,
            VisitSource = VisitSource.WalkIn,
            VisitType = VisitType.Consultation,
            Status = VisitStatus.Completed,
            VisitDate = visitTime,
            Diagnosis = "Confidential diagnosis",
            FollowUpDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
            FollowUpNotes = "Recheck crown"
        };
        db.Visits.Add(vPending);
        db.Appointments.Add(new Appointment
        {
            PatientId = pPending.PatientId,
            DoctorId = doc.DoctorId,
            StartTime = visitTime.AddDays(3),
            EndTime = visitTime.AddDays(3).AddMinutes(30),
            Status = AppointmentStatus.Cancelled
        });

        // 2) Completed visit with FollowUpDate + a Booked appointment after VisitDate => NOT PENDING
        db.Visits.Add(new Visit
        {
            PatientId = pBooked.PatientId,
            DoctorId = doc.DoctorId,
            VisitSource = VisitSource.WalkIn,
            VisitType = VisitType.Consultation,
            Status = VisitStatus.Completed,
            VisitDate = visitTime,
            FollowUpDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7))
        });
        db.Appointments.Add(new Appointment
        {
            PatientId = pBooked.PatientId,
            DoctorId = doc.DoctorId,
            StartTime = visitTime.AddDays(4),
            EndTime = visitTime.AddDays(4).AddMinutes(30),
            Status = AppointmentStatus.Booked
        });

        // 3) Amended visit: original had FollowUpDate, amendment cleared it => NOT PENDING
        var vOriginal = new Visit
        {
            PatientId = pAmended.PatientId,
            DoctorId = doc.DoctorId,
            VisitSource = VisitSource.WalkIn,
            VisitType = VisitType.Consultation,
            Status = VisitStatus.Completed,
            VisitDate = visitTime,
            FollowUpDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)),
            Version = 1
        };
        db.Visits.Add(vOriginal);
        await db.SaveChangesAsync();

        db.Visits.Add(new Visit
        {
            PatientId = pAmended.PatientId,
            DoctorId = doc.DoctorId,
            VisitSource = VisitSource.WalkIn,
            VisitType = VisitType.Consultation,
            Status = VisitStatus.Completed,
            VisitDate = visitTime.AddHours(1),
            FollowUpDate = null,
            PreviousVisitId = vOriginal.VisitId,
            Version = 2,
            AmendmentReason = "No follow-up needed"
        });
        await db.SaveChangesAsync();

        var service = new FollowUpService(db);
        var result = await service.GetPendingFollowUpsAsync(null, CancellationToken.None);

        var item = Assert.Single(result);
        Assert.Equal(vPending.VisitId, item.VisitId);
        Assert.Equal(pPending.PatientId, item.PatientId);
        Assert.Equal("Recheck crown", item.FollowUpNotes);
    }

    [Fact]
    public async Task AppointmentService_UpcomingAndPastViews_FilterAndSortOnServer()
    {
        await using var db = await CreateDbAsync();
        var docUser = new User { FullName = "Dr Omar", Email = $"omar-{Guid.NewGuid():N}@test.local", Role = Role.Doctor, IsActive = true, PasswordHash = "x" };
        var doc = new Doctor { User = docUser, Specialty = "Ortho" };
        var p = new Patient { FullName = "Test P", DateOfBirth = new DateOnly(1990, 1, 1), Gender = "Male", Phone = "01000000201", Email = "t@test.local" };
        db.Doctors.Add(doc);
        db.Patients.Add(p);
        await db.SaveChangesAsync();

        var pastOld = DateTime.UtcNow.AddDays(-5);
        var pastRecent = DateTime.UtcNow.AddDays(-2);
        var upcomingSoon = DateTime.UtcNow.AddDays(1);
        var upcomingLater = DateTime.UtcNow.AddDays(4);

        db.Appointments.AddRange(
            new Appointment { PatientId = p.PatientId, DoctorId = doc.DoctorId, StartTime = pastOld, EndTime = pastOld.AddMinutes(30), Status = AppointmentStatus.Completed },
            new Appointment { PatientId = p.PatientId, DoctorId = doc.DoctorId, StartTime = pastRecent, EndTime = pastRecent.AddMinutes(30), Status = AppointmentStatus.Completed },
            new Appointment { PatientId = p.PatientId, DoctorId = doc.DoctorId, StartTime = upcomingLater, EndTime = upcomingLater.AddMinutes(30), Status = AppointmentStatus.Booked },
            new Appointment { PatientId = p.PatientId, DoctorId = doc.DoctorId, StartTime = upcomingSoon, EndTime = upcomingSoon.AddMinutes(30), Status = AppointmentStatus.Booked });
        await db.SaveChangesAsync();

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Scheduling:TimeZone"] = "UTC"
        }).Build();
        var service = new AppointmentService(db, new StubCalendarService(), config, NullLogger<AppointmentService>.Instance);

        var upcoming = await service.GetAsync(null, null, null, null, null, 1, 10, CancellationToken.None, "upcoming", null);
        Assert.Equal(2, upcoming.TotalCount);
        Assert.True(upcoming.Items[0].StartTime < upcoming.Items[1].StartTime);

        var past = await service.GetAsync(null, null, null, null, null, 1, 10, CancellationToken.None, "past", null);
        Assert.Equal(2, past.TotalCount);
        Assert.True(past.Items[0].StartTime > past.Items[1].StartTime);
    }

    [Fact]
    public async Task MedicalPrivacy_StaffIsRefusedVisitsControllerAndGetsNoVisitsInProfile()
    {
        var visitsAuth = (AuthorizeAttribute)Attribute.GetCustomAttribute(
            typeof(VisitsController), typeof(AuthorizeAttribute))!;
        Assert.Equal("Admin,Doctor", visitsAuth.Roles);

        var followUpsAuth = (AuthorizeAttribute)Attribute.GetCustomAttribute(
            typeof(FollowUpsController), typeof(AuthorizeAttribute))!;
        Assert.Equal("Staff", followUpsAuth.Roles);

        await using var db = await CreateDbAsync();
        var docUser = new User { FullName = "Dr Mona", Email = $"mona-{Guid.NewGuid():N}@test.local", Role = Role.Doctor, IsActive = true, PasswordHash = "x" };
        var doc = new Doctor { User = docUser, Specialty = "General" };
        var patient = new Patient { FullName = "Private Patient", DateOfBirth = new DateOnly(1990, 1, 1), Gender = "Female", Phone = "01000000301", Email = "priv@test.local" };
        db.Doctors.Add(doc);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        db.Visits.Add(new Visit
        {
            PatientId = patient.PatientId,
            DoctorId = doc.DoctorId,
            VisitSource = VisitSource.WalkIn,
            VisitType = VisitType.Consultation,
            Status = VisitStatus.Completed,
            VisitDate = DateTime.UtcNow.AddDays(-1),
            Diagnosis = "Secret Diagnosis",
            ClinicalNotes = "Secret Notes"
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
                HttpContext = new DefaultHttpContext { User = StaffPrincipal() }
            }
        };

        var res = await controller.GetProfile(patient.PatientId, visitService, apptService, fileService, CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(res.Result);
        var profile = Assert.IsType<PatientProfileResponse>(ok.Value);
        Assert.Empty(profile.Visits);
    }
}
