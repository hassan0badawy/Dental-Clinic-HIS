using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

public partial class PatientsController
{
    [HttpGet("{id:int}/profile")]
    public async Task<ActionResult<PatientProfileResponse>> GetProfile(
        int id,
        [FromServices] VisitService visits,
        [FromServices] AppointmentService appointments,
        [FromServices] FileService files,
        CancellationToken ct)
    {
        var patient = await _managementService.GetByIdAsync(id, ct);
        if (patient is null) return NotFound(new { message = "Patient not found." });

        var canAccess = await _access.CanAccessPatientAsync(User, id, ct);
        if (!canAccess)
        {
            return Ok(new PatientProfileResponse(
                patient,
                Array.Empty<AppointmentResponse>(),
                Array.Empty<VisitResponse>(),
                Array.Empty<PatientFileResponse>(),
                false));
        }

        // These services share a scoped DbContext, so await each query in sequence.
        IReadOnlyList<VisitResponse> visitHistory;
        if (User.IsInRole("Staff"))
        {
            visitHistory = Array.Empty<VisitResponse>();
        }
        else
        {
            var loadedVisits = await visits.GetByPatientAsync(id, ct);
            if (loadedVisits is null) return NotFound(new { message = "Patient not found." });
            visitHistory = loadedVisits;
        }
        var appointmentHistory = await appointments.GetByPatientAsync(id, ct);
        var patientFiles = await files.ListForPatientAsync(id, ct);
        if (patientFiles is null) return NotFound(new { message = "Patient not found." });

        return Ok(new PatientProfileResponse(patient, appointmentHistory, visitHistory, patientFiles, true));
    }
}
