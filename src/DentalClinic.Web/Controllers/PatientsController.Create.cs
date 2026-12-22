// OWNER: P3 - POST /api/patients

using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

public partial class PatientsController
{
    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin,Staff")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5 * 1024 * 1024)]
    public async Task<ActionResult<PatientResponse>> Create(
        [FromForm] CreatePatientRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var patient = await _registrationService.RegisterAsync(request, cancellationToken);
            var response = PatientResponse.FromPatient(patient);
            return CreatedAtAction(nameof(GetById), new { id = patient.PatientId }, response);
        }
        catch (PatientValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
        catch (PatientEmailConflictException exception)
        {
            return Conflict(new { message = exception.Message, errors = new { email = new[] { exception.Message } } });
        }
        catch (PatientPhoneConflictException exception)
        {
            return Conflict(new { message = exception.Message, errors = new { phone = new[] { exception.Message } } });
        }
    }
}
