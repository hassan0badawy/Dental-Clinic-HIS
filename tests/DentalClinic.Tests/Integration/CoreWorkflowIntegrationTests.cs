using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models.Enums;
using Xunit;

namespace DentalClinic.Tests.Integration;

public sealed class CoreWorkflowIntegrationTests
{
    [Fact]
    public async Task AuthFlow_LoginMeAndLogout_WorksEndToEnd()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAnonymousClient();

        // Unauthenticated /me returns 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);

        // Login succeeds
        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = CustomWebApplicationFactory.AdminEmail,
            password = CustomWebApplicationFactory.AdminPassword
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

        // /me returns signed-in profile
        var meResp = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
        var meJson = await meResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(CustomWebApplicationFactory.AdminEmail, meJson.GetProperty("email").GetString());
        Assert.Equal("Admin", meJson.GetProperty("role").GetString());

        // Logout clears cookie
        var logoutResp = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, logoutResp.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task AdminCreatesDoctorViaUsersApi_DoctorAppearsInDoctorsApiAndAdminStats()
    {
        using var factory = new CustomWebApplicationFactory();
        using var adminClient = await factory.CreateAuthenticatedClientAsync(
            CustomWebApplicationFactory.AdminEmail,
            CustomWebApplicationFactory.AdminPassword);

        var createResp = await adminClient.PostAsJsonAsync("/api/users", new CreateStaffUserRequest
        {
            FullName = "Dr. Hana Youssef",
            Email = "hana@example.test",
            Password = "Password@123",
            Role = "Doctor",
            Phone = "01099887766"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var doctors = await adminClient.GetFromJsonAsync<JsonElement[]>("/api/doctors");
        Assert.NotNull(doctors);
        Assert.Contains(doctors!, d => d.GetProperty("fullName").GetString() == "Dr. Hana Youssef");

        var stats = await adminClient.GetFromJsonAsync<DashboardStatsResponse>("/api/admin/stats");
        Assert.NotNull(stats);
        Assert.Equal(1, stats!.TotalDoctors);
        Assert.Equal(1, stats.ActiveDoctors);
        Assert.Single(stats.DoctorWorkload, d => d.DoctorName == "Dr. Hana Youssef");
    }

    [Fact]
    public async Task StaffCreatesPatient_DoctorCompletesVisit_AdminDashboardReflectsBoth()
    {
        using var factory = new CustomWebApplicationFactory();
        using var adminClient = await factory.CreateAuthenticatedClientAsync(
            CustomWebApplicationFactory.AdminEmail,
            CustomWebApplicationFactory.AdminPassword);

        // 1. Admin creates a Doctor account
        var doctorEmail = "dr.flow@example.test";
        var doctorPassword = "Password@123";
        var createDocResp = await adminClient.PostAsJsonAsync("/api/users", new CreateStaffUserRequest
        {
            FullName = "Dr. Flow Test",
            Email = doctorEmail,
            Password = doctorPassword,
            Role = "Doctor"
        });
        Assert.Equal(HttpStatusCode.Created, createDocResp.StatusCode);

        // 2. Staff registers a patient (multipart/form-data without photo)
        using var staffClient = await factory.CreateAuthenticatedClientAsync(
            CustomWebApplicationFactory.StaffEmail,
            CustomWebApplicationFactory.StaffPassword);

        using var patientForm = new MultipartFormDataContent
        {
            { new StringContent("Youssef Ali"), "FullName" },
            { new StringContent("1995-04-12"), "DateOfBirth" },
            { new StringContent("Male"), "Gender" },
            { new StringContent("01011223344"), "Phone" },
            { new StringContent("youssef@example.test"), "Email" }
        };
        var patientResp = await staffClient.PostAsync("/api/patients", patientForm);
        Assert.Equal(HttpStatusCode.Created, patientResp.StatusCode);
        var patient = await patientResp.Content.ReadFromJsonAsync<PatientResponse>();
        Assert.NotNull(patient);

        // 3. Staff books a 30-minute appointment so the doctor has access to the patient
        using var doctorClient = await factory.CreateAuthenticatedClientAsync(doctorEmail, doctorPassword);
        var myDoctorJson = await doctorClient.GetFromJsonAsync<JsonElement>("/api/visits/my-doctor");
        var doctorId = myDoctorJson.GetProperty("doctorId").GetInt32();

        var appointmentDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
        if (appointmentDate.DayOfWeek == DayOfWeek.Friday)
            appointmentDate = appointmentDate.AddDays(1);

        var slots = await staffClient.GetFromJsonAsync<List<AvailabilitySlotResponse>>(
            $"/api/doctors/{doctorId}/availability?date={appointmentDate:yyyy-MM-dd}&durationMinutes=30");
        Assert.NotNull(slots);
        Assert.NotEmpty(slots!);

        var appointmentResp = await staffClient.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest
        {
            PatientId = patient!.PatientId,
            DoctorId = doctorId,
            StartTime = slots![0].Start,
            DurationMinutes = 30
        });
        Assert.Equal(HttpStatusCode.Created, appointmentResp.StatusCode);
        var appointment = await appointmentResp.Content.ReadFromJsonAsync<AppointmentResponse>();
        Assert.NotNull(appointment);

        // 4. Doctor creates and completes the scheduled visit
        var visitResp = await doctorClient.PostAsJsonAsync("/api/visits", new CreateVisitRequest
        {
            PatientId = patient.PatientId,
            DoctorId = doctorId,
            AppointmentId = appointment!.AppointmentId,
            VisitType = VisitType.Consultation,
            Diagnosis = "Routine checkup",
            ClinicalNotes = "All teeth healthy."
        });
        Assert.Equal(HttpStatusCode.Created, visitResp.StatusCode);
        var visit = await visitResp.Content.ReadFromJsonAsync<VisitResponse>();
        Assert.NotNull(visit);

        var completeResp = await doctorClient.PatchAsJsonAsync(
            $"/api/visits/{visit!.VisitId}/status",
            new UpdateVisitStatusRequest { Status = VisitStatus.Completed });
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);

        // 5. Admin Dashboard reflects live patient + completed visit + doctor workload
        var stats = await adminClient.GetFromJsonAsync<DashboardStatsResponse>("/api/admin/stats");
        Assert.NotNull(stats);
        Assert.Equal(1, stats!.TotalPatients);
        Assert.Equal(1, stats.TotalCompletedVisits);

        var workload = Assert.Single(stats.DoctorWorkload, d => d.DoctorId == doctorId);
        Assert.Equal(1, workload.CompletedVisits);
        Assert.Equal(0, workload.InProgressVisits);
    }
}
