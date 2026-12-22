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
    public async Task AdjacentSlotsForDifferentPatientsAreAllowedAndDoctorOverlapIsRejected()
    {
        await using var db = await CreateDbAsync();
        var (patient, doctor) = await SeedEntitiesAsync(db);
        var adjacentPatient = new Patient
        {
            FullName = "Adjacent Patient",
            DateOfBirth = new DateOnly(1985, 5, 5),
            Gender = "Other",
            Phone = "556",
            Email = $"adjacent-{Guid.NewGuid():N}@test.local"
        };
        var overlappingPatient = new Patient
        {
            FullName = "Overlapping Patient",
            DateOfBirth = new DateOnly(1980, 5, 5),
            Gender = "Other",
            Phone = "557",
            Email = $"overlap-{Guid.NewGuid():N}@test.local"
        };
        db.Patients.AddRange(adjacentPatient, overlappingPatient);
        await db.SaveChangesAsync();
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
            PatientId = adjacentPatient.PatientId, DoctorId = doctor.DoctorId,
            StartTime = start.AddMinutes(30), DurationMinutes = 30
        });
        Assert.Equal(AppointmentStatus.Booked, adjacent.Status);

        await Assert.ThrowsAsync<AppointmentConflictException>(() =>
            service.BookAsync(new BookAppointmentRequest
            {
                PatientId = overlappingPatient.PatientId, DoctorId = doctor.DoctorId,
                StartTime = start, DurationMinutes = 30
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

        await service.BookAsync(new BookAppointmentRequest { PatientId = patient.PatientId, DoctorId = doctor.DoctorId, StartTime = start, DurationMinutes = 30 });
        await Assert.ThrowsAsync<AppointmentConflictException>(() =>
            service.BookAsync(new BookAppointmentRequest
            {
                PatientId = patient.PatientId,
                DoctorId = secondDoctor.DoctorId,
                StartTime = start,
                DurationMinutes = 30
            }));
    }

    [Fact]
    public async Task CairoDayAllowsAtMostTwoBookedAppointmentsWithDifferentDoctorsAndIgnoresCancelled()
    {
        await using var db = await CreateDbAsync();
        var (patient, firstDoctor) = await SeedEntitiesAsync(db);
        var secondDoctor = await AddDoctorAsync(db, "Second Cairo Doctor");
        var thirdDoctor = await AddDoctorAsync(db, "Third Cairo Doctor");
        var service = CreateService(db, timezone: "Africa/Cairo");
        var start = FutureCairoWorkingTime();

        var first = await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = patient.PatientId,
            DoctorId = firstDoctor.DoctorId,
            StartTime = start,
            DurationMinutes = 30
        });

        await Assert.ThrowsAsync<AppointmentConflictException>(() =>
            service.BookAsync(new BookAppointmentRequest
            {
                PatientId = patient.PatientId,
                DoctorId = firstDoctor.DoctorId,
                StartTime = start.AddHours(1),
                DurationMinutes = 30
            }));

        await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = patient.PatientId,
            DoctorId = secondDoctor.DoctorId,
            StartTime = start.AddHours(1),
            DurationMinutes = 30
        });

        await Assert.ThrowsAsync<AppointmentConflictException>(() =>
            service.BookAsync(new BookAppointmentRequest
            {
                PatientId = patient.PatientId,
                DoctorId = thirdDoctor.DoctorId,
                StartTime = start.AddHours(2),
                DurationMinutes = 30
            }));

        await service.CancelAsync(first.AppointmentId);
        var replacement = await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = patient.PatientId,
            DoctorId = thirdDoctor.DoctorId,
            StartTime = start.AddHours(2),
            DurationMinutes = 30
        });

        Assert.Equal(AppointmentStatus.Booked, replacement.Status);
    }

    [Fact]
    public async Task RescheduleCannotMoveAppointmentIntoAFullCairoDay()
    {
        await using var db = await CreateDbAsync();
        var (patient, firstDoctor) = await SeedEntitiesAsync(db);
        var secondDoctor = await AddDoctorAsync(db, "Reschedule Doctor Two");
        var thirdDoctor = await AddDoctorAsync(db, "Reschedule Doctor Three");
        var service = CreateService(db, timezone: "Africa/Cairo");
        var firstDayStart = FutureCairoWorkingTime();
        var nextDayStart = firstDayStart.AddDays(1);
        var nextDayLocal = TimeZoneInfo.ConvertTimeFromUtc(
            nextDayStart, TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo"));
        if (nextDayLocal.DayOfWeek == DayOfWeek.Friday)
        {
            nextDayStart = nextDayStart.AddDays(1);
        }

        var first = await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = patient.PatientId,
            DoctorId = firstDoctor.DoctorId,
            StartTime = firstDayStart,
            DurationMinutes = 30
        });
        await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = patient.PatientId,
            DoctorId = secondDoctor.DoctorId,
            StartTime = firstDayStart.AddHours(1),
            DurationMinutes = 30
        });
        var toMove = await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = patient.PatientId,
            DoctorId = thirdDoctor.DoctorId,
            StartTime = nextDayStart,
            DurationMinutes = 30
        });

        await Assert.ThrowsAsync<AppointmentConflictException>(() =>
            service.RescheduleAsync(toMove.AppointmentId, new RescheduleRequest
            {
                StartTime = firstDayStart.AddHours(2),
                DurationMinutes = 30
            }));

        Assert.Equal(AppointmentStatus.Booked, (await service.GetByIdAsync(first.AppointmentId, CancellationToken.None))!.Status);
    }

    [Fact]
    public async Task AvailabilityAndBookingRespectClinicClosingTimeForEachDuration()
    {
        await using var db = await CreateDbAsync();
        var (patient, doctor) = await SeedEntitiesAsync(db);
        var service = CreateService(db);
        var date = DateOnly.FromDateTime(FutureWorkingTime());

        var fifteenMinuteSlots = await service.GetAvailabilityAsync(doctor.DoctorId, date, 15);
        var thirtyMinuteSlots = await service.GetAvailabilityAsync(doctor.DoctorId, date, 30);
        var sixtyMinuteSlots = await service.GetAvailabilityAsync(doctor.DoctorId, date, 60);

        Assert.Equal(new TimeSpan(16, 15, 0), fifteenMinuteSlots[^1].Start.TimeOfDay);
        Assert.Equal(new TimeSpan(16, 0, 0), thirtyMinuteSlots[^1].Start.TimeOfDay);
        Assert.Equal(new TimeSpan(15, 30, 0), sixtyMinuteSlots[^1].Start.TimeOfDay);
        Assert.Equal(new TimeSpan(9, 0, 0), fifteenMinuteSlots[0].Start.TimeOfDay);

        await service.BookAsync(new BookAppointmentRequest
        {
            PatientId = patient.PatientId,
            DoctorId = doctor.DoctorId,
            StartTime = date.ToDateTime(new TimeOnly(16, 0)),
            DurationMinutes = 30
        });

        await Assert.ThrowsAsync<AppointmentValidationException>(() =>
            service.BookAsync(new BookAppointmentRequest
            {
                PatientId = patient.PatientId,
                DoctorId = doctor.DoctorId,
                StartTime = date.ToDateTime(new TimeOnly(16, 30)),
                DurationMinutes = 15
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
            Phone = "556",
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

    [Fact]
    public async Task NonThirtyMinuteDurationIsRejected()
    {
        await using var db = await CreateDbAsync();
        var (patient, doctor) = await SeedEntitiesAsync(db);
        var service = CreateService(db);
        var controller = new DentalClinic.Web.Controllers.AppointmentsController(service)
        {
            ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
                {
                    User = new System.Security.Claims.ClaimsPrincipal(
                        new System.Security.Claims.ClaimsIdentity(
                            [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, "Staff")],
                            "TestAuth"))
                }
            }
        };
        var start = FutureWorkingTime();
        var date = DateOnly.FromDateTime(start);

        foreach (var invalidDuration in new[] { 15, 45, 60 })
        {
            var bookInvalid = await controller.Book(new BookAppointmentRequest
            {
                PatientId = patient.PatientId,
                DoctorId = doctor.DoctorId,
                StartTime = start,
                DurationMinutes = invalidDuration
            }, CancellationToken.None);
            Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(bookInvalid);

            var availInvalid = await controller.Availability(
                doctor.DoctorId, date.ToString("yyyy-MM-dd"), invalidDuration, CancellationToken.None);
            Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(availInvalid);
        }

        var bookDefault = await controller.Book(new BookAppointmentRequest
        {
            PatientId = patient.PatientId,
            DoctorId = doctor.DoctorId,
            StartTime = start,
            DurationMinutes = null
        }, CancellationToken.None);
        var created = Assert.IsType<Microsoft.AspNetCore.Mvc.CreatedAtActionResult>(bookDefault);
        var bookedDefault = Assert.IsType<AppointmentResponse>(created.Value);
        Assert.Equal(TimeSpan.FromMinutes(30), bookedDefault.EndTime - bookedDefault.StartTime);

        foreach (var invalidDuration in new[] { 15, 45, 60 })
        {
            var rescheduleInvalid = await controller.Reschedule(bookedDefault.AppointmentId, new RescheduleRequest
            {
                StartTime = start.AddHours(1),
                DurationMinutes = invalidDuration
            }, CancellationToken.None);
            Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(rescheduleInvalid);
        }

        var rescheduleDefault = await controller.Reschedule(bookedDefault.AppointmentId, new RescheduleRequest
        {
            StartTime = start.AddHours(1),
            DurationMinutes = null
        }, CancellationToken.None);
        var ok = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(rescheduleDefault);
        var rescheduledDefault = Assert.IsType<AppointmentResponse>(ok.Value);
        Assert.Equal(TimeSpan.FromMinutes(30), rescheduledDefault.EndTime - rescheduledDefault.StartTime);
    }

    [Fact]
    public void AppointmentsControllerRestrictsAdminAndLimitsBookingToStaff()
    {
        var controllerType = typeof(DentalClinic.Web.Controllers.AppointmentsController);
        var classAuth = (Microsoft.AspNetCore.Authorization.AuthorizeAttribute)Attribute.GetCustomAttribute(
            controllerType, typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute))!;
        Assert.Equal("Doctor,Staff", classAuth.Roles);

        var bookMethod = controllerType.GetMethod(nameof(DentalClinic.Web.Controllers.AppointmentsController.Book))!;
        var bookAuth = (Microsoft.AspNetCore.Authorization.AuthorizeAttribute)Attribute.GetCustomAttribute(
            bookMethod, typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute))!;
        Assert.Equal("Staff", bookAuth.Roles);

        foreach (var methodName in new[] { "Reschedule", "Cancel" })
        {
            var method = controllerType.GetMethod(methodName)!;
            var auth = (Microsoft.AspNetCore.Authorization.AuthorizeAttribute)Attribute.GetCustomAttribute(
                method, typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute))!;
            Assert.Equal("Staff", auth.Roles);
        }

        foreach (var methodName in new[] { "UpdateStatus", "Resync" })
        {
            var method = controllerType.GetMethod(methodName)!;
            var auth = (Microsoft.AspNetCore.Authorization.AuthorizeAttribute)Attribute.GetCustomAttribute(
                method, typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute))!;
            Assert.Equal("Doctor,Staff", auth.Roles);
        }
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

    private static AppointmentService CreateService(
        ApplicationDbContext db,
        ICalendarService? calendar = null,
        string timezone = "UTC")
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Scheduling:WorkingHoursStart"] = "09:00",
            ["Scheduling:WorkingHoursEnd"] = "16:30",
            ["Scheduling:SlotLengthMinutes"] = "15",
            ["Scheduling:WorkingDays:0"] = "Saturday",
            ["Scheduling:WorkingDays:1"] = "Sunday",
            ["Scheduling:WorkingDays:2"] = "Monday",
            ["Scheduling:WorkingDays:3"] = "Tuesday",
            ["Scheduling:WorkingDays:4"] = "Wednesday",
            ["Scheduling:WorkingDays:5"] = "Thursday",
            ["Scheduling:TimeZone"] = timezone
        }).Build();
        return new AppointmentService(db, calendar ?? new FakeCalendarService(), config, NullLogger<AppointmentService>.Instance);
    }

    private static async Task<Doctor> AddDoctorAsync(ApplicationDbContext db, string name)
    {
        var doctor = new Doctor
        {
            User = new User
            {
                FullName = name,
                Email = $"{Guid.NewGuid():N}@test.local",
                Role = Role.Doctor,
                IsActive = true,
                PasswordHash = "x"
            },
            Specialty = "General"
        };
        db.Doctors.Add(doctor);
        await db.SaveChangesAsync();
        return doctor;
    }

    private static DateTime FutureCairoWorkingTime()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        var localDate = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).Date.AddDays(7);
        while (localDate.DayOfWeek == DayOfWeek.Friday)
        {
            localDate = localDate.AddDays(1);
        }

        return TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(localDate.AddHours(10), DateTimeKind.Unspecified),
            zone);
    }

    private static DateTime FutureWorkingTime()
    {
        var date = DateTime.UtcNow.Date.AddDays(7);
        while (date.DayOfWeek is DayOfWeek.Friday) date = date.AddDays(1);
        return date.AddHours(10);
    }
}
