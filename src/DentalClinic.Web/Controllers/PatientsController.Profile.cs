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

        // These services share a scoped DbContext, so await each query in sequence.
        var visitHistory = await visits.GetByPatientAsync(id, ct);
        if (visitHistory is null) return NotFound(new { message = "Patient not found." });
        var appointmentHistory = await appointments.GetByPatientAsync(id, ct);
        var patientFiles = await files.ListForPatientAsync(id, ct);
        if (patientFiles is null) return NotFound(new { message = "Patient not found." });

        return Ok(new PatientProfileResponse(patient, appointmentHistory, visitHistory, patientFiles));
    }
}
