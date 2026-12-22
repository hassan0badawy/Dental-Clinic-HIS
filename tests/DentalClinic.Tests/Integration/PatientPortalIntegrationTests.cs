using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Data;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DentalClinic.Tests.Integration;

public sealed class PatientPortalIntegrationTests
{
    [Fact]
    public async Task PortalEntryPageIsPublicAndPortalDashboardRequiresAuthentication()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAnonymousClient();

        var entryResponse = await client.GetAsync("/pages/register-account.html");
        Assert.Equal(HttpStatusCode.OK, entryResponse.StatusCode);
        var entryPage = await entryResponse.Content.ReadAsStringAsync();
        Assert.Contains("patient-login-form", entryPage);
        Assert.Contains("patient-signup-form", entryPage);

        var homePage = await client.GetStringAsync("/");
        Assert.Contains("href=\"/pages/register-account.html\"", homePage);
        Assert.DoesNotContain("Coming Soon", homePage, StringComparison.OrdinalIgnoreCase);

        var dashboardResponse = await client.GetAsync("/pages/patient-portal.html");
        Assert.Equal(HttpStatusCode.Redirect, dashboardResponse.StatusCode);
        Assert.Equal("/pages/register-account.html", dashboardResponse.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task PatientSignInAcceptsNormalizedEgyptianPhoneAndRejectsMismatch()
    {
        using var factory = new CustomWebApplicationFactory();
        var patient = NewPatient("portal-login@example.test", "01012345678");
        await factory.SeedAsync(db =>
        {
            db.Patients.Add(patient);
            return Task.CompletedTask;
        });

        using var client = factory.CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/api/patient-auth/login", new
        {
            email = "PORTAL-LOGIN@example.test",
            phone = "+20 (10) 12345678"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal("Patient", me.GetProperty("role").GetString());
        Assert.Equal(patient.PatientId, me.GetProperty("patientId").GetInt32());

        using var alternateClient = factory.CreateAnonymousClient();
        var internationalPrefix = await alternateClient.PostAsJsonAsync("/api/patient-auth/login", new
        {
            email = patient.Email,
            phone = "0020 10 12345678"
        });
        Assert.Equal(HttpStatusCode.OK, internationalPrefix.StatusCode);

        using var wrongClient = factory.CreateAnonymousClient();
        var mismatch = await wrongClient.PostAsJsonAsync("/api/patient-auth/login", new
        {
            email = patient.Email,
            phone = "01099999999"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, mismatch.StatusCode);
        var mismatchBody = await mismatch.Content.ReadAsStringAsync();
        Assert.Contains("Email or phone number is incorrect.", mismatchBody);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await wrongClient.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task PatientSignUpCreatesAndSignsInAccountAndDuplicateEmailIsGenericConflict()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAnonymousClient();

        var response = await client.PostAsync("/api/patient-auth/register", CreateSignupForm(
            "New Portal Patient", "new-portal@example.test", "01033334444"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal("Patient", me.GetProperty("role").GetString());
        Assert.Equal("New Portal Patient", me.GetProperty("fullName").GetString());

        using var duplicateClient = factory.CreateAnonymousClient();
        var duplicate = await duplicateClient.PostAsync("/api/patient-auth/register", CreateSignupForm(
            "Another Patient", "NEW-PORTAL@example.test", "01055556666"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var duplicateBody = await duplicate.Content.ReadAsStringAsync();
        Assert.Contains("Unable to create an account with those details.", duplicateBody);
        Assert.DoesNotContain("already exists", duplicateBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("new-portal@example.test", duplicateBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PatientPortalReturnsOnlyOwnedSafeAppointments()
    {
        using var factory = new CustomWebApplicationFactory();
        var patient = NewPatient("own-data@example.test", "01011112222");
        patient.PhotoPath = "/uploads/patients/own-photo.webp";
        var otherPatient = NewPatient("other-data@example.test", "01077778888");
        var doctor = NewDoctor("Dr Patient One", "private-doctor@example.test", "private-calendar@example.test");
        var otherDoctor = NewDoctor("Dr Patient Two", "other-doctor@example.test", "other-calendar@example.test");
        await factory.SeedAsync(async db =>
        {
            db.Patients.AddRange(patient, otherPatient);
            db.Doctors.AddRange(doctor, otherDoctor);
            await db.SaveChangesAsync();
            db.Appointments.AddRange(
                NewAppointment(patient.PatientId, doctor.DoctorId, DateTime.UtcNow.AddDays(10), "private clinical note"),
                NewAppointment(otherPatient.PatientId, otherDoctor.DoctorId, DateTime.UtcNow.AddDays(11), "other patient note"));
        });

        using var client = await SignInAsync(factory, patient.Email!, patient.Phone);
        var profile = await client.GetFromJsonAsync<JsonElement>("/api/patient-portal/me");
        Assert.Equal(patient.FullName, profile.GetProperty("fullName").GetString());
        Assert.Equal("/api/patient-portal/me/photo", profile.GetProperty("photoUrl").GetString());

        var appointments = await client.GetFromJsonAsync<JsonElement[]>("/api/patient-portal/appointments");
        var appointment = Assert.Single(appointments!);
        Assert.Equal("Dr Patient One", appointment.GetProperty("doctorName").GetString());
        Assert.False(appointment.TryGetProperty("patientId", out _));
        Assert.False(appointment.TryGetProperty("notes", out _));
        Assert.False(appointment.TryGetProperty("calendarSyncError", out _));
        Assert.False(appointment.TryGetProperty("calendarId", out _));

        var responseBody = appointment.GetRawText();
        Assert.DoesNotContain("private clinical note", responseBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private-doctor@example.test", responseBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private-calendar@example.test", responseBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PatientCanUpdateOwnProfileAndPhotoButCannotSelectAnotherPatient()
    {
        using var factory = new CustomWebApplicationFactory();
        var patient = NewPatient("profile-owner@example.test", "01022223333");
        patient.PhotoPath = "/uploads/patients/old-profile-photo.png";
        var otherPatient = NewPatient("profile-other@example.test", "01088889999");
        await factory.SeedAsync(db =>
        {
            db.Patients.AddRange(patient, otherPatient);
            return Task.CompletedTask;
        });

        using var client = await SignInAsync(factory, patient.Email!, patient.Phone);
        string? savedPhotoPath = null;
        try
        {
            using var form = new MultipartFormDataContent();
            AddProfileFields(form, "Updated Patient Name", "updated-profile@example.test",
                "01033334444", "Updated clinic address");
            form.Add(new StringContent(otherPatient.PatientId.ToString()), "PatientId");
            var photo = new ByteArrayContent(Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/lFcAAAAASUVORK5CYII="));
            photo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(photo, "Photo", "profile.png");

            var response = await client.PutAsync("/api/patient-portal/me", form);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var profile = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(patient.PatientId, profile.GetProperty("patientId").GetInt32());
            // Read-only fields (FullName, DateOfBirth, Gender) are ignored and preserved
            Assert.Equal(patient.FullName, profile.GetProperty("fullName").GetString());
            Assert.Equal("updated-profile@example.test", profile.GetProperty("email").GetString());
            Assert.Equal("Updated clinic address", profile.GetProperty("address").GetString());
            Assert.Equal("/api/patient-portal/me/photo", profile.GetProperty("photoUrl").GetString());

            var photoResponse = await client.GetAsync("/api/patient-portal/me/photo");
            Assert.Equal(HttpStatusCode.OK, photoResponse.StatusCode);

            using var otherClient = await SignInAsync(factory, otherPatient.Email!, otherPatient.Phone);
            Assert.Equal(HttpStatusCode.NotFound, (await otherClient.GetAsync("/api/patient-portal/me/photo")).StatusCode);

            var duplicateEmailForm = new MultipartFormDataContent();
            AddProfileFields(duplicateEmailForm, "Updated Patient Name",
                otherPatient.Email!, "01033334444", "Updated clinic address");
            using (duplicateEmailForm)
            {
                var duplicateResponse = await client.PutAsync("/api/patient-portal/me", duplicateEmailForm);
                Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
                var duplicateBody = await duplicateResponse.Content.ReadAsStringAsync();
                Assert.Contains("Unable to update your profile with those details.", duplicateBody);
                Assert.DoesNotContain(otherPatient.Email!, duplicateBody, StringComparison.OrdinalIgnoreCase);
            }

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var storedOwner = await db.Patients.AsNoTracking()
                .SingleAsync(item => item.PatientId == patient.PatientId);
            var storedOther = await db.Patients.AsNoTracking()
                .SingleAsync(item => item.PatientId == otherPatient.PatientId);
            Assert.Equal("updated-profile@example.test", storedOwner.Email);
            Assert.Equal("Updated clinic address", storedOwner.Address);
            Assert.Equal(patient.FullName, storedOwner.FullName);
            savedPhotoPath = storedOwner.PhotoPath;
            Assert.False(string.IsNullOrWhiteSpace(savedPhotoPath));
            Assert.Equal(otherPatient.Email, storedOther.Email);
            Assert.Equal(otherPatient.FullName, storedOther.FullName);
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<PhotoStorageService>().Delete(savedPhotoPath);
        }
    }

    [Fact]
    public async Task PatientCanReadOwnVisitHistoryAndFilesWithoutInternalOrOtherPatientData()
    {
        using var factory = new CustomWebApplicationFactory();
        var patient = NewPatient("history-owner@example.test", "01022223333");
        var otherPatient = NewPatient("history-other@example.test", "01088889999");
        var doctor = NewDoctor("Dr History", "history-doctor@example.test", "private-calendar@example.test");
        var otherDoctor = NewDoctor("Dr Other History", "other-history@example.test", null);
        var ownVisit = new Visit
        {
            Patient = patient,
            Doctor = doctor,
            VisitType = VisitType.Treatment,
            Status = VisitStatus.Completed,
            VisitDate = DateTime.UtcNow.AddDays(-2),
            Diagnosis = "Dental diagnosis",
            ClinicalNotes = "PRIVATE INTERNAL CLINICAL NOTES",
            FollowUpDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
            FollowUpNotes = "PRIVATE FOLLOW-UP NOTE",
            Version = 2,
            AmendmentReason = "PRIVATE AMENDMENT REASON",
            Procedures =
            [
                new Procedure
                {
                    Name = "Filling",
                    ToothNumber = 12,
                    Notes = "PRIVATE PROCEDURE NOTE"
                }
            ]
        };
        var otherVisit = new Visit
        {
            Patient = otherPatient,
            Doctor = otherDoctor,
            VisitType = VisitType.Consultation,
            Status = VisitStatus.Completed,
            VisitDate = DateTime.UtcNow.AddDays(-1),
            Diagnosis = "OTHER PATIENT DIAGNOSIS",
            ClinicalNotes = "OTHER PATIENT NOTES"
        };
        PatientFile? otherFile = null;
        await factory.SeedAsync(async db =>
        {
            db.Patients.AddRange(patient, otherPatient);
            db.Doctors.AddRange(doctor, otherDoctor);
            db.Visits.AddRange(
                ownVisit,
                otherVisit,
                new Visit
                {
                    Patient = patient,
                    Doctor = doctor,
                    VisitType = VisitType.Consultation,
                    Status = VisitStatus.InProgress,
                    VisitDate = DateTime.UtcNow.AddHours(-1),
                    Diagnosis = "HIDDEN IN PROGRESS"
                },
                new Visit
                {
                    Patient = patient,
                    Doctor = doctor,
                    VisitType = VisitType.Consultation,
                    Status = VisitStatus.Cancelled,
                    VisitDate = DateTime.UtcNow.AddDays(-3),
                    Diagnosis = "HIDDEN CANCELLED"
                });
            await db.SaveChangesAsync();
            otherFile = new PatientFile
            {
                PatientId = otherPatient.PatientId,
                Category = FileCategory.Report,
                OriginalFileName = "other-patient-secret.pdf",
                StoredFileName = $"{Guid.NewGuid():N}.pdf",
                ContentType = "application/pdf",
                SizeBytes = 20,
                Description = "OTHER PATIENT FILE",
                UploadedByUserId = otherDoctor.User.UserId
            };
            db.PatientFiles.Add(otherFile);
        });

        PatientFileResponse? uploadedFile;
        using (var scope = factory.Services.CreateScope())
        {
            var fileService = scope.ServiceProvider.GetRequiredService<FileService>();
            var bytes = Encoding.UTF8.GetBytes("%PDF-1.4\npatient report\n");
            using var stream = new MemoryStream(bytes);
            var upload = new FormFile(stream, 0, bytes.Length, "File", "patient-report.pdf")
            {
                Headers = new HeaderDictionary(),
                ContentType = "application/pdf"
            };
            uploadedFile = await fileService.UploadAsync(
                patient.PatientId,
                new UploadPatientFileRequest
                {
                    File = upload,
                    Category = FileCategory.Report,
                    VisitId = ownVisit.VisitId,
                    Description = "Your treatment report"
                },
                doctor.User.UserId);
        }

        Assert.NotNull(uploadedFile);
        try
        {
            using var client = await SignInAsync(factory, patient.Email!, patient.Phone);
            var visits = await client.GetFromJsonAsync<JsonElement[]>("/api/patient-portal/visits");
            var visit = Assert.Single(visits!);
            Assert.Equal("Dental diagnosis", visit.GetProperty("diagnosis").GetString());
            Assert.Equal("Dr History", visit.GetProperty("doctorName").GetString());
            Assert.Equal("PRIVATE INTERNAL CLINICAL NOTES", visit.GetProperty("clinicalNotes").GetString());
            Assert.Equal("PRIVATE FOLLOW-UP NOTE", visit.GetProperty("followUpNotes").GetString());
            Assert.Equal("PRIVATE PROCEDURE NOTE", visit.GetProperty("procedures")[0].GetProperty("notes").GetString());
            Assert.False(visit.TryGetProperty("patientId", out _));
            Assert.False(visit.TryGetProperty("doctorId", out _));
            Assert.False(visit.TryGetProperty("amendmentReason", out _));
            Assert.False(visit.TryGetProperty("appointmentId", out _));

            var visitBody = visit.GetRawText();
            Assert.DoesNotContain("PRIVATE AMENDMENT REASON", visitBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("history-doctor@example.test", visitBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("private-calendar@example.test", visitBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("OTHER PATIENT", visitBody, StringComparison.OrdinalIgnoreCase);

            var files = await client.GetFromJsonAsync<JsonElement[]>("/api/patient-portal/files");
            var file = Assert.Single(files!);
            Assert.Equal("patient-report.pdf", file.GetProperty("fileName").GetString());
            Assert.False(file.TryGetProperty("patientId", out _));
            Assert.False(file.TryGetProperty("visitId", out _));
            Assert.False(file.TryGetProperty("uploadedByUserId", out _));
            Assert.False(file.TryGetProperty("uploadedByName", out _));
            Assert.DoesNotContain("OTHER PATIENT", file.GetRawText(), StringComparison.OrdinalIgnoreCase);

            var download = await client.GetAsync(
                $"/api/patient-portal/files/{uploadedFile!.FileId}/download");
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            Assert.Equal("%PDF-1.4\npatient report\n",
                Encoding.UTF8.GetString(await download.Content.ReadAsByteArrayAsync()));

            var otherDownload = await client.GetAsync(
                $"/api/patient-portal/files/{otherFile!.PatientFileId}/download");
            Assert.Equal(HttpStatusCode.NotFound, otherDownload.StatusCode);
        }
        finally
        {
            using var cleanupScope = factory.Services.CreateScope();
            await cleanupScope.ServiceProvider.GetRequiredService<FileService>()
                .DeleteAsync(uploadedFile!.FileId, doctor.User.UserId, isAdmin: false);
        }
    }

    [Fact]
    public async Task PatientCanManageOnlyOwnAppointmentsAndCannotSupplyAnotherPatientId()
    {
        using var factory = new CustomWebApplicationFactory();
        var patient = NewPatient("manage-own@example.test", "01022223333");
        var otherPatient = NewPatient("manage-other@example.test", "01088889999");
        var doctor = NewDoctor("Dr Own", "own-doctor@example.test", null);
        var otherDoctor = NewDoctor("Dr Other", "other-doctor-manage@example.test", null);
        var start = FutureCairoWorkingTime();
        Appointment otherAppointment = null!;
        await factory.SeedAsync(async db =>
        {
            db.Patients.AddRange(patient, otherPatient);
            db.Doctors.AddRange(doctor, otherDoctor);
            await db.SaveChangesAsync();
            otherAppointment = NewAppointment(otherPatient.PatientId, otherDoctor.DoctorId, start, "not for this patient");
            db.Appointments.Add(otherAppointment);
        });

        using var client = await SignInAsync(factory, patient.Email!, patient.Phone);
        var book = await client.PostAsJsonAsync("/api/patient-portal/appointments", new
        {
            patientId = otherPatient.PatientId,
            doctorId = doctor.DoctorId,
            startTime = start,
            durationMinutes = 30
        });
        Assert.Equal(HttpStatusCode.Created, book.StatusCode);
        var booked = await book.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(booked.TryGetProperty("patientId", out _));
        var appointmentId = booked.GetProperty("appointmentId").GetInt32();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var storedAppointment = await db.Appointments.AsNoTracking()
                .SingleAsync(appointment => appointment.AppointmentId == appointmentId);
            Assert.Equal(patient.PatientId, storedAppointment.PatientId);
        }

        var rescheduleOwn = await client.PutAsJsonAsync(
            $"/api/patient-portal/appointments/{appointmentId}/reschedule",
            new { startTime = start.AddHours(1), durationMinutes = 30 });
        Assert.Equal(HttpStatusCode.OK, rescheduleOwn.StatusCode);

        var cancelOther = await client.PostAsync(
            $"/api/patient-portal/appointments/{otherAppointment.AppointmentId}/cancel", null);
        Assert.Equal(HttpStatusCode.NotFound, cancelOther.StatusCode);

        var rescheduleOther = await client.PutAsJsonAsync(
            $"/api/patient-portal/appointments/{otherAppointment.AppointmentId}/reschedule",
            new { startTime = start.AddHours(2), durationMinutes = 30 });
        Assert.Equal(HttpStatusCode.NotFound, rescheduleOther.StatusCode);

        var cancelOwn = await client.PostAsync(
            $"/api/patient-portal/appointments/{appointmentId}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelOwn.StatusCode);
        var cancelled = await cancelOwn.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());

        // Non-30-minute booking and rescheduling are rejected
        var invalidDuration = await client.PostAsJsonAsync("/api/patient-portal/appointments", new
        {
            doctorId = doctor.DoctorId,
            startTime = start.AddDays(1),
            durationMinutes = 45
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidDuration.StatusCode);

        // Changing a past scheduled appointment is rejected
        Appointment pastAppointment = null!;
        await factory.SeedAsync(db =>
        {
            pastAppointment = NewAppointment(patient.PatientId, doctor.DoctorId, DateTime.UtcNow.AddHours(-2), "past");
            db.Appointments.Add(pastAppointment);
            return Task.CompletedTask;
        });

        var cancelPast = await client.PostAsync(
            $"/api/patient-portal/appointments/{pastAppointment.AppointmentId}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, cancelPast.StatusCode);

        var reschedulePast = await client.PutAsJsonAsync(
            $"/api/patient-portal/appointments/{pastAppointment.AppointmentId}/reschedule",
            new { startTime = start.AddDays(2), durationMinutes = 30 });
        Assert.Equal(HttpStatusCode.Conflict, reschedulePast.StatusCode);
    }

    [Fact]
    public async Task PatientReceivesForbiddenForStaffEndpoints()
    {
        using var factory = new CustomWebApplicationFactory();
        var patient = NewPatient("staff-denied@example.test", "01044445555");
        await factory.SeedAsync(db =>
        {
            db.Patients.Add(patient);
            return Task.CompletedTask;
        });
        using var client = await SignInAsync(factory, patient.Email!, patient.Phone);

        var paths = new[]
        {
            "/api/patients",
            "/api/patients/1/visits",
            "/api/visits/my-doctor",
            "/api/files/1/download",
            "/api/admin/stats",
            "/api/users",
            "/api/appointments",
            "/api/doctors",
            "/api/doctors/admin",
            "/api/auth/me"
        };
        foreach (var path in paths)
        {
            var response = path == "/api/auth/me"
                ? await client.PutAsJsonAsync(path, new { fullName = "Patient" })
                : await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task PatientAuthEndpointsRejectHoneypotAndLimitRequestsByIp()
    {
        using var factory = new CustomWebApplicationFactory();
        using var honeypotClient = factory.CreateAnonymousClient();
        var honeypot = await honeypotClient.PostAsJsonAsync("/api/patient-auth/login", new
        {
            email = "bot@example.test",
            phone = "01012345678",
            website = "filled"
        });
        Assert.Equal(HttpStatusCode.BadRequest, honeypot.StatusCode);

        using var rateFactory = new CustomWebApplicationFactory();
        using var limitedClient = rateFactory.CreateAnonymousClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var response = await limitedClient.PostAsJsonAsync("/api/patient-auth/login", new
            {
                email = "missing@example.test",
                phone = "01012345678"
            });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var limited = await limitedClient.PostAsJsonAsync("/api/patient-auth/login", new
        {
            email = "missing@example.test",
            phone = "01012345678"
        });
        Assert.Equal((HttpStatusCode)429, limited.StatusCode);
        var body = await limited.Content.ReadAsStringAsync();
        Assert.Contains("\"message\"", body);
        Assert.Contains("\"errors\"", body);
    }

    [Fact]
    public async Task PatientVisits_ShowsPreviousCompletedVersionWhileAmendmentIsInProgress()
    {
        using var factory = new CustomWebApplicationFactory();
        var patient = NewPatient("amend-patient@example.test", "01077776666");
        var doctor = NewDoctor("Dr Amend", "amend-doc@example.test", null);
        var original = new Visit
        {
            Patient = patient,
            Doctor = doctor,
            VisitType = VisitType.Consultation,
            Status = VisitStatus.Completed,
            VisitDate = DateTime.UtcNow.AddDays(-3),
            Diagnosis = "Original completed diagnosis",
            ClinicalNotes = "Original clinical notes",
            Version = 1
        };
        Visit inProgressAmendment = null!;
        await factory.SeedAsync(async db =>
        {
            db.Patients.Add(patient);
            db.Doctors.Add(doctor);
            db.Visits.Add(original);
            await db.SaveChangesAsync();

            inProgressAmendment = new Visit
            {
                PatientId = patient.PatientId,
                DoctorId = doctor.DoctorId,
                VisitType = VisitType.Consultation,
                Status = VisitStatus.InProgress,
                VisitDate = DateTime.UtcNow.AddHours(-1),
                Diagnosis = "Draft amendment",
                PreviousVisitId = original.VisitId,
                Version = 2,
                AmendmentReason = "Updating diagnosis"
            };
            db.Visits.Add(inProgressAmendment);
        });

        using var client = await SignInAsync(factory, patient.Email!, patient.Phone);
        var visits = await client.GetFromJsonAsync<JsonElement[]>("/api/patient-portal/visits");
        var shown = Assert.Single(visits!);
        Assert.Equal("Original completed diagnosis", shown.GetProperty("diagnosis").GetString());
        Assert.Equal("Original clinical notes", shown.GetProperty("clinicalNotes").GetString());
    }

    private static async Task<HttpClient> SignInAsync(
        CustomWebApplicationFactory factory,
        string email,
        string phone)
    {
        var client = factory.CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/api/patient-auth/login", new { email, phone });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return client;
    }

    private static MultipartFormDataContent CreateSignupForm(string fullName, string email, string phone)
    {
        return new MultipartFormDataContent
        {
            { new StringContent(fullName), "FullName" },
            { new StringContent("1990-04-12"), "DateOfBirth" },
            { new StringContent(phone), "Phone" },
            { new StringContent(email), "Email" },
            { new StringContent("Female"), "Gender" },
            { new StringContent(""), "Website" }
        };
    }

    private static void AddProfileFields(
        MultipartFormDataContent form,
        string fullName,
        string email,
        string phone,
        string address)
    {
        form.Add(new StringContent(fullName), "FullName");
        form.Add(new StringContent("1990-04-12"), "DateOfBirth");
        form.Add(new StringContent(phone), "Phone");
        form.Add(new StringContent(email), "Email");
        form.Add(new StringContent("Other"), "Gender");
        form.Add(new StringContent(address), "Address");
    }

    private static Patient NewPatient(string email, string phone) => new()
    {
        FullName = $"Patient {email.Split('@')[0]}",
        DateOfBirth = new DateOnly(1990, 4, 12),
        Gender = "Other",
        Phone = phone,
        Email = email
    };

    private static Doctor NewDoctor(string name, string email, string? calendarId) => new()
    {
        User = new User
        {
            FullName = name,
            Email = email,
            PasswordHash = "not-used",
            Role = Role.Doctor,
            IsActive = true
        },
        Specialty = "General Dentistry",
        CalendarId = calendarId
    };

    private static Appointment NewAppointment(
        int patientId,
        int doctorId,
        DateTime start,
        string notes) => new()
    {
        PatientId = patientId,
        DoctorId = doctorId,
        StartTime = start,
        EndTime = start.AddMinutes(30),
        Notes = notes,
        Status = AppointmentStatus.Booked,
        CalendarSyncError = "internal calendar detail"
    };

    private static DateTime FutureCairoWorkingTime()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        var localDate = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).Date.AddDays(14);
        while (localDate.DayOfWeek == DayOfWeek.Friday)
        {
            localDate = localDate.AddDays(1);
        }

        return TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(localDate.AddHours(10), DateTimeKind.Unspecified),
            zone);
    }
}
