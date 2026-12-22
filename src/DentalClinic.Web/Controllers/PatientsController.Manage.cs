// OWNER: P4 - GET list / GET by id / PUT / DELETE

using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

public partial class PatientsController
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<PatientResponse>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _managementService.GetPagedAsync(
            Math.Max(page, 1),
            Math.Clamp(pageSize, 1, 50),
            search,
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PatientResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var patient = await _managementService.GetByIdAsync(id, cancellationToken);
        return patient is null ? NotFound() : Ok(patient);
    }

    [HttpPut("{id:int}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin,Staff")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5 * 1024 * 1024)]
    public async Task<ActionResult<PatientResponse>> Update(
        int id,
        [FromForm] UpdatePatientRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var patient = await _managementService.UpdateAsync(id, request, cancellationToken);
            return patient is null ? NotFound() : Ok(patient);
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

    [HttpDelete("{id:int}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin,Staff")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _managementService.DeleteAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }
}
