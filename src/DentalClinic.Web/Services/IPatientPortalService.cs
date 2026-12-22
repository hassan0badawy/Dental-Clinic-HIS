using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;

namespace DentalClinic.Web.Services;

public interface IPatientPortalService
{
    Task<Patient?> FindMatchingPatientAsync(string email, string phone, CancellationToken cancellationToken);
    Task<Patient> RegisterAsync(PatientPortalSignUpRequest request, CancellationToken cancellationToken);
    Task<PatientResponse?> GetProfileAsync(int patientId, CancellationToken cancellationToken);
    Task<PatientResponse?> UpdateProfileAsync(
        int patientId,
        PatientPortalProfileUpdateRequest request,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<PatientPortalVisitResponse>?> GetVisitsAsync(
        int patientId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<PatientPortalFileResponse>?> GetFilesAsync(
        int patientId,
        CancellationToken cancellationToken);
    Task<StoredFileContent?> OpenFileAsync(
        int patientId,
        int fileId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<PatientPortalDoctorResponse>> GetDoctorsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AvailabilitySlotResponse>> GetAvailabilityAsync(
        int doctorId, DateOnly date, int? durationMinutes, CancellationToken cancellationToken);
    Task<IReadOnlyList<PatientPortalAppointmentResponse>> GetAppointmentsAsync(
        int patientId, CancellationToken cancellationToken);
    Task<PatientPortalAppointmentResponse?> GetAppointmentAsync(
        int patientId, int appointmentId, CancellationToken cancellationToken);
    Task<PatientPortalAppointmentResponse> BookAsync(
        int patientId, PatientPortalBookAppointmentRequest request, CancellationToken cancellationToken);
    Task<PatientPortalAppointmentResponse?> RescheduleAsync(
        int patientId, int appointmentId, PatientPortalRescheduleRequest request, CancellationToken cancellationToken);
    Task<PatientPortalAppointmentResponse?> CancelAsync(
        int patientId, int appointmentId, CancellationToken cancellationToken);
}
