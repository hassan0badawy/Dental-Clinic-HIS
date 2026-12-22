using System.Net;
using System.Net.Http.Json;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DentalClinic.Tests.Integration;

public sealed class AdminStatsIntegrationTests
{
    [Theory]
    [InlineData("/api/admin/stats")]
    [InlineData("/api/admin/stats/appointments")]
    [InlineData("/api/admin/stats/visits/monthly")]
    [InlineData("/api/admin/stats/doctors/workload")]
    public async Task AdminStatsEndpoints_Return401_WhenAnonymous(string url)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAnonymousClient();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AdminStatsEndpoints_Return403_WhenSignedInAsStaffOrDoctor()
    {
        using var factory = new CustomWebApplicationFactory();
        const string doctorEmail = "dr.rbac@example.test";
        const string doctorPassword = "Doctor@12345";

        await factory.SeedAsync(async db =>
        {
            using var scope = factory.Services.CreateScope();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
            var doctorUser = new User
            {
                FullName = "Dr. RBAC Test",
                Email = doctorEmail,
                Role = Role.Doctor,
                IsActive = true
            };
            doctorUser.PasswordHash = hasher.HashPassword(doctorUser, doctorPassword);
            db.Users.Add(doctorUser);
            await db.SaveChangesAsync();
            db.Doctors.Add(new Doctor { UserId = doctorUser.UserId, Specialty = "General" });
        });

        using var staffClient = await factory.CreateAuthenticatedClientAsync(
            CustomWebApplicationFactory.StaffEmail,
            CustomWebApplicationFactory.StaffPassword);
        using var doctorClient = await factory.CreateAuthenticatedClientAsync(doctorEmail, doctorPassword);

        var endpoints = new[]
        {
            "/api/admin/stats",
            "/api/admin/stats/appointments",
            "/api/admin/stats/visits/monthly",
            "/api/admin/stats/doctors/workload"
        };

        foreach (var url in endpoints)
        {
            var staffResp = await staffClient.GetAsync(url);
            var docResp = await doctorClient.GetAsync(url);

            Assert.Equal(HttpStatusCode.Forbidden, staffResp.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, docResp.StatusCode);
        }
    }

    [Fact]
    public async Task AdminStatsEndpoints_ReturnAccurateAggregations_AndExcludeSupersededAmendedVisits()
    {
        using var factory = new CustomWebApplicationFactory();
        var nowUtc = DateTime.UtcNow;
        var currentMonthDate = new DateTime(nowUtc.Year, nowUtc.Month, 15, 10, 0, 0, DateTimeKind.Utc);
        var prevMonthDate = new DateTime(nowUtc.Year, nowUtc.Month, 1, 10, 0, 0, DateTimeKind.Utc).AddMonths(-1).AddDays(10);

        await factory.SeedAsync(async db =>
        {
            using var scope = factory.Services.CreateScope();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

            var docUser1 = new User { FullName = "Dr. Amina", Email = "amina@example.test", Role = Role.Doctor, IsActive = true };
            docUser1.PasswordHash = hasher.HashPassword(docUser1, "Doctor@12345");
            var docUser2 = new User { FullName = "Dr. Karim", Email = "karim@example.test", Role = Role.Doctor, IsActive = false };
            docUser2.PasswordHash = hasher.HashPassword(docUser2, "Doctor@12345");
            db.Users.AddRange(docUser1, docUser2);
            await db.SaveChangesAsync();

            var doc1 = new Doctor { UserId = docUser1.UserId, Specialty = "Orthodontics" };
            var doc2 = new Doctor { UserId = docUser2.UserId, Specialty = "Implantology" };
            db.Doctors.AddRange(doc1, doc2);

            var p1 = new Patient { FullName = "Patient One", DateOfBirth = new DateOnly(1990, 1, 1), Gender = "Male", Phone = "01000000001", Email = "p1@example.test" };
            var p2 = new Patient { FullName = "Patient Two", DateOfBirth = new DateOnly(1992, 5, 10), Gender = "Female", Phone = "01000000002", Email = "p2@example.test" };
            var p3 = new Patient { FullName = "Patient Three", DateOfBirth = new DateOnly(1985, 8, 20), Gender = "Male", Phone = "01000000003", Email = "p3@example.test" };
            db.Patients.AddRange(p1, p2, p3);
            await db.SaveChangesAsync();

            // 5 appointments: 2 Booked (1 upcoming, 1 past), 1 Completed, 1 Cancelled, 1 NoShow
            db.Appointments.AddRange(
                new Appointment { PatientId = p1.PatientId, DoctorId = doc1.DoctorId, StartTime = nowUtc.AddDays(3), EndTime = nowUtc.AddDays(3).AddMinutes(30), Status = AppointmentStatus.Booked },
                new Appointment { PatientId = p2.PatientId, DoctorId = doc1.DoctorId, StartTime = nowUtc.AddDays(-2), EndTime = nowUtc.AddDays(-2).AddMinutes(30), Status = AppointmentStatus.Booked },
                new Appointment { PatientId = p1.PatientId, DoctorId = doc1.DoctorId, StartTime = nowUtc.AddDays(-5), EndTime = nowUtc.AddDays(-5).AddMinutes(30), Status = AppointmentStatus.Completed },
                new Appointment { PatientId = p3.PatientId, DoctorId = doc2.DoctorId, StartTime = nowUtc.AddDays(-4), EndTime = nowUtc.AddDays(-4).AddMinutes(30), Status = AppointmentStatus.Cancelled },
                new Appointment { PatientId = p2.PatientId, DoctorId = doc2.DoctorId, StartTime = nowUtc.AddDays(-1), EndTime = nowUtc.AddDays(-1).AddMinutes(30), Status = AppointmentStatus.NoShow }
            );

            // Visits:
            // - doc1: 1 InProgress, 1 Completed (current month), 1 amended chain (v1 Completed -> v2 Completed, current month)
            // - doc2: 1 Completed (previous month)
            var vAmendedOriginal = new Visit
            {
                PatientId = p1.PatientId,
                DoctorId = doc1.DoctorId,
                VisitType = VisitType.Treatment,
                Status = VisitStatus.Completed,
                VisitDate = currentMonthDate,
                Version = 1,
                Diagnosis = "Initial diagnosis"
            };
            db.Visits.Add(vAmendedOriginal);
            await db.SaveChangesAsync();

            db.Visits.AddRange(
                new Visit
                {
                    PatientId = p1.PatientId,
                    DoctorId = doc1.DoctorId,
                    VisitType = VisitType.Treatment,
                    Status = VisitStatus.Completed,
                    VisitDate = currentMonthDate,
                    PreviousVisitId = vAmendedOriginal.VisitId,
                    Version = 2,
                    AmendmentReason = "Added tooth number detail",
                    Diagnosis = "Updated diagnosis"
                },
                new Visit
                {
                    PatientId = p2.PatientId,
                    DoctorId = doc1.DoctorId,
                    VisitType = VisitType.Consultation,
                    Status = VisitStatus.Completed,
                    VisitDate = currentMonthDate
                },
                new Visit
                {
                    PatientId = p3.PatientId,
                    DoctorId = doc1.DoctorId,
                    VisitType = VisitType.FollowUp,
                    Status = VisitStatus.InProgress,
                    VisitDate = currentMonthDate
                },
                new Visit
                {
                    PatientId = p2.PatientId,
                    DoctorId = doc2.DoctorId,
                    VisitType = VisitType.Consultation,
                    Status = VisitStatus.Completed,
                    VisitDate = prevMonthDate
                }
            );

            // 3 contact messages: 2 unread, 1 read
            db.ContactMessages.AddRange(
                new ContactMessage { FullName = "Visitor 1", Email = "v1@example.test", Message = "Question about teeth cleaning prices.", IsRead = false },
                new ContactMessage { FullName = "Visitor 2", Email = "v2@example.test", Message = "Do you accept Saturday walk-ins?", IsRead = false },
                new ContactMessage { FullName = "Visitor 3", Email = "v3@example.test", Message = "Thank you for the great appointment.", IsRead = true }
            );
        });

        using var adminClient = await factory.CreateAuthenticatedClientAsync(
            CustomWebApplicationFactory.AdminEmail,
            CustomWebApplicationFactory.AdminPassword);

        var stats = await adminClient.GetFromJsonAsync<DashboardStatsResponse>("/api/admin/stats?months=6");
        Assert.NotNull(stats);
        Assert.Equal(3, stats!.TotalPatients);
        Assert.Equal(2, stats.TotalDoctors);
        Assert.Equal(1, stats.ActiveDoctors);
        Assert.Equal(1, stats.TotalStaff);
        Assert.Equal(5, stats.TotalAppointments);
        Assert.Equal(3, stats.TotalCompletedVisits); // v1 excluded because superseded by v2
        Assert.Equal(2, stats.UnreadContactMessages);

        // Appointments by status
        var apptMap = stats.AppointmentsByStatus.ToDictionary(x => x.Status, x => x.Count);
        Assert.Equal(4, apptMap.Count);
        Assert.Equal(2, apptMap["Booked"]);
        Assert.Equal(1, apptMap["Completed"]);
        Assert.Equal(1, apptMap["Cancelled"]);
        Assert.Equal(1, apptMap["NoShow"]);

        // Completed visits per month
        Assert.Equal(6, stats.CompletedVisitsPerMonth.Count);
        var currentMonthEntry = Assert.Single(stats.CompletedVisitsPerMonth, m => m.Year == currentMonthDate.Year && m.Month == currentMonthDate.Month);
        var prevMonthEntry = Assert.Single(stats.CompletedVisitsPerMonth, m => m.Year == prevMonthDate.Year && m.Month == prevMonthDate.Month);
        Assert.Equal(2, currentMonthEntry.Count); // doc1 v2 + doc1 consultation (v1 excluded)
        Assert.Equal(1, prevMonthEntry.Count);    // doc2 consultation

        // Doctor workload
        var doc1Workload = Assert.Single(stats.DoctorWorkload, d => d.DoctorName == "Dr. Amina");
        Assert.True(doc1Workload.IsActive);
        Assert.Equal(3, doc1Workload.TotalAppointments);
        Assert.Equal(1, doc1Workload.UpcomingAppointments);
        Assert.Equal(2, doc1Workload.CompletedVisits);
        Assert.Equal(1, doc1Workload.InProgressVisits);

        var doc2Workload = Assert.Single(stats.DoctorWorkload, d => d.DoctorName == "Dr. Karim");
        Assert.False(doc2Workload.IsActive);
        Assert.Equal(2, doc2Workload.TotalAppointments);
        Assert.Equal(0, doc2Workload.UpcomingAppointments);
        Assert.Equal(1, doc2Workload.CompletedVisits);
        Assert.Equal(0, doc2Workload.InProgressVisits);

        // Focused endpoints match
        var appointmentsOnly = await adminClient.GetFromJsonAsync<List<AppointmentStatusCountDto>>("/api/admin/stats/appointments");
        Assert.Equal(4, appointmentsOnly!.Count);

        var monthlyOnly = await adminClient.GetFromJsonAsync<List<MonthlyVisitCountDto>>("/api/admin/stats/visits/monthly?months=6");
        Assert.Equal(6, monthlyOnly!.Count);

        var workloadOnly = await adminClient.GetFromJsonAsync<List<DoctorWorkloadDto>>("/api/admin/stats/doctors/workload");
        Assert.Equal(2, workloadOnly!.Count);
    }
}
