using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Services;

public sealed class PatientPortalService : IPatientPortalService
{
    private readonly ApplicationDbContext _db;
    private readonly PatientRegistrationService _registration;
    private readonly PatientManagementService _patients;
    private readonly AppointmentService _appointments;
    private readonly VisitService _visits;
    private readonly FileService _files;

    public PatientPortalService(
        ApplicationDbContext db,
        PatientRegistrationService registration,
        PatientManagementService patients,
        AppointmentService appointments,
        VisitService visits,
        FileService files)
    {
        _db = db;
        _registration = registration;
        _patients = patients;
        _appointments = appointments;
        _visits = visits;
        _files = files;
    }

    public async Task<Patient?> FindMatchingPatientAsync(
        string email,
        string phone,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var normalizedPhone = NormalizePhone(phone);
        if (normalizedPhone.Length == 0)
        {
            return null;
        }

        var patient = await _db.Patients.AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Email != null && item.Email.ToLower() == normalizedEmail,
                cancellationToken);

        return patient is not null &&
               NormalizePhone(patient.Phone) == normalizedPhone
            ? patient
            : null;
    }

    public Task<Patient> RegisterAsync(
        PatientPortalSignUpRequest request,
        CancellationToken cancellationToken)
    {
        var patientRequest = new CreatePatientRequest
        {
            FullName = request.FullName,
            DateOfBirth = request.DateOfBirth,
            Phone = request.Phone,
            Email = request.Email,
            Gender = request.Gender,
            Address = request.Address,
            Photo = request.Photo
        };
        return _registration.RegisterAsync(patientRequest, cancellationToken);
    }

    public Task<PatientResponse?> GetProfileAsync(int patientId, CancellationToken cancellationToken) =>
        _patients.GetByIdAsync(patientId, cancellationToken);

    public Task<PatientResponse?> UpdateProfileAsync(
        int patientId,
        PatientPortalProfileUpdateRequest request,
        CancellationToken cancellationToken) =>
        _patients.UpdateAsync(patientId, new UpdatePatientRequest
        {
            FullName = request.FullName,
            DateOfBirth = request.DateOfBirth,
            Phone = request.Phone,
            Email = request.Email,
            Gender = request.Gender,
            Address = request.Address,
            Photo = request.Photo,
            RemovePhoto = request.RemovePhoto
        }, cancellationToken);

    public async Task<IReadOnlyList<PatientPortalVisitResponse>?> GetVisitsAsync(
        int patientId,
        CancellationToken cancellationToken)
    {
        var visits = await _visits.GetByPatientAsync(patientId, cancellationToken);
        return visits?
            .Where(visit => visit.SupersededByVisitId is null)
            .Select(visit => new PatientPortalVisitResponse(
                visit.DoctorName,
                visit.VisitType.ToString(),
                visit.Status.ToString(),
                visit.VisitDate,
                visit.Diagnosis,
                visit.FollowUpDate,
                visit.Procedures
                    .Select(procedure => new PatientPortalProcedureResponse(
                        procedure.Name,
                        procedure.ToothNumber,
                        procedure.PerformedAt))
                    .ToList()))
            .ToList();
    }

    public async Task<IReadOnlyList<PatientPortalFileResponse>?> GetFilesAsync(
        int patientId,
        CancellationToken cancellationToken)
    {
        var files = await _files.ListForPatientAsync(patientId, cancellationToken);
        return files?
            .Select(file => new PatientPortalFileResponse(
                file.FileId,
                file.Category,
                file.FileName,
                file.SizeBytes,
                file.Description,
                file.UploadedAt))
            .ToList();
    }

    public Task<StoredFileContent?> OpenFileAsync(
        int patientId,
        int fileId,
        CancellationToken cancellationToken) =>
        _files.OpenForPatientAsync(patientId, fileId, cancellationToken);

    public async Task<IReadOnlyList<PatientPortalDoctorResponse>> GetDoctorsAsync(
        CancellationToken cancellationToken) =>
        await _db.Doctors.AsNoTracking()
            .Where(doctor => doctor.User.IsActive)
            .OrderBy(doctor => doctor.User.FullName)
            .Select(doctor => new PatientPortalDoctorResponse(
                doctor.DoctorId,
                doctor.User.FullName,
                doctor.Specialty))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AvailabilitySlotResponse>> GetAvailabilityAsync(
        int doctorId,
        DateOnly date,
        int? durationMinutes,
        CancellationToken cancellationToken) =>
        await _appointments.GetAvailabilityAsync(doctorId, date, durationMinutes, cancellationToken);

    public async Task<IReadOnlyList<PatientPortalAppointmentResponse>> GetAppointmentsAsync(
        int patientId,
        CancellationToken cancellationToken)
    {
        var appointments = await _appointments.GetByPatientAsync(patientId, cancellationToken);
        return appointments.Select(ToPortalResponse).ToList();
    }

    public async Task<PatientPortalAppointmentResponse?> GetAppointmentAsync(
        int patientId,
        int appointmentId,
        CancellationToken cancellationToken)
    {
        var appointment = await _appointments.GetByIdAsync(appointmentId, cancellationToken);
        return appointment is null || appointment.PatientId != patientId
            ? null
            : ToPortalResponse(appointment);
    }

    public async Task<PatientPortalAppointmentResponse> BookAsync(
        int patientId,
        PatientPortalBookAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        var appointment = await _appointments.BookAsync(new BookAppointmentRequest
        {
            PatientId = patientId,
            DoctorId = request.DoctorId,
            StartTime = request.StartTime.UtcDateTime,
            DurationMinutes = request.DurationMinutes
        }, cancellationToken);
        return ToPortalResponse(appointment);
    }

    public async Task<PatientPortalAppointmentResponse?> RescheduleAsync(
        int patientId,
        int appointmentId,
        PatientPortalRescheduleRequest request,
        CancellationToken cancellationToken)
    {
        var appointment = await _appointments.GetByIdAsync(appointmentId, cancellationToken);
        if (appointment is null || appointment.PatientId != patientId)
        {
            return null;
        }

        var updated = await _appointments.RescheduleAsync(appointmentId, new RescheduleRequest
        {
            StartTime = request.StartTime.UtcDateTime,
            DurationMinutes = request.DurationMinutes
        }, cancellationToken);
        return updated is null ? null : ToPortalResponse(updated);
    }

    public async Task<PatientPortalAppointmentResponse?> CancelAsync(
        int patientId,
        int appointmentId,
        CancellationToken cancellationToken)
    {
        var appointment = await _appointments.GetByIdAsync(appointmentId, cancellationToken);
        if (appointment is null || appointment.PatientId != patientId)
        {
            return null;
        }

        var cancelled = await _appointments.CancelAsync(appointmentId, cancellationToken);
        return cancelled is null ? null : ToPortalResponse(cancelled);
    }

    private static PatientPortalAppointmentResponse ToPortalResponse(AppointmentResponse appointment) =>
        new(
            appointment.AppointmentId,
            appointment.DoctorId,
            appointment.DoctorName,
            appointment.Specialty,
            new DateTimeOffset(DateTime.SpecifyKind(appointment.StartTime, DateTimeKind.Utc)),
            new DateTimeOffset(DateTime.SpecifyKind(appointment.EndTime, DateTimeKind.Utc)),
            appointment.Status);

    private static string NormalizePhone(string phone)
    {
        var digits = new string(phone.Where(character => character is >= '0' and <= '9').ToArray());
        if (digits.StartsWith("0020", StringComparison.Ordinal))
        {
            return $"0{digits[4..]}";
        }

        if (digits.StartsWith("20", StringComparison.Ordinal))
        {
            return $"0{digits[2..]}";
        }

        return digits;
    }
}
