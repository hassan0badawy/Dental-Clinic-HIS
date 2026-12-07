// OWNER: P3 - POST /api/patients

using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

public partial class PatientsController
{
    [HttpPost]
    [Authorize(Roles = "Admin,Staff,Doctor")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> Create(
        [FromForm] CreatePatientRequest request,
        [FromServices] PatientRegistrationService registrationService,
        CancellationToken cancellationToken)
    {
        var result = await registrationService.RegisterAsync(request, cancellationToken);

        if (!result.Success || result.Patient is null)
        {
            return StatusCode(result.StatusCode, new
            {
                message = result.ErrorMessage ?? "Unable to register patient."
            });
        }

        var patient = result.Patient;

        return StatusCode(StatusCodes.Status201Created, new
        {
            message = "Patient registered successfully.",
            patient = new
            {
                patient.PatientId,
                patient.FullName,
                patient.DateOfBirth,
                patient.Gender,
                patient.Phone,
                patient.Email,
                patient.Address,
                photoPath = patient.PhotoPath,
                photoUrl = patient.PhotoPath
            }
        });
    }
}
