using System.Security.Claims;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Route("api")]
[Authorize(Policy = "ClinicStaff")]
public sealed class FilesController : ControllerBase
{
    private readonly FileService _files;
    private readonly DoctorPatientAccessService _access;

    public FilesController(FileService files, DoctorPatientAccessService access)
    {
        _files = files;
        _access = access;
    }

    [HttpGet("patients/{patientId:int}/files")]
    public async Task<IActionResult> List(int patientId, CancellationToken ct)
    {
        if (!await _access.CanAccessPatientAsync(User, patientId, ct)) return Forbid();
        var files = await _files.ListForPatientAsync(patientId, ct);
        return files is null ? NotFound(new { message = "Patient not found." }) : Ok(files);
    }

    [HttpPost("patients/{patientId:int}/files")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = FileService.MaxFileSize)]
    public async Task<IActionResult> Upload(int patientId, [FromForm] UploadPatientFileRequest request, CancellationToken ct)
    {
        if (!await _access.CanAccessPatientAsync(User, patientId, ct)) return Forbid();
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        try
        {
            var file = await _files.UploadAsync(patientId, request, userId, ct);
            return file is null
                ? NotFound(new { message = "Patient not found." })
                : CreatedAtAction(nameof(Download), new { fileId = file.FileId }, file);
        }
        catch (FileValidationException ex)
        {
            return BadRequest(new { message = ex.Message, errors = ex.Errors });
        }
    }

    [HttpGet("files/{fileId:int}/download")]
    public async Task<IActionResult> Download(int fileId, [FromQuery] bool inline, CancellationToken ct)
    {
        if (!await _access.CanAccessFileAsync(User, fileId, ct)) return Forbid();
        var file = await _files.OpenAsync(fileId, ct);
        if (file is null) return NotFound(new { message = "File not found." });

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";
        if (inline)
        {
            Response.Headers["Content-Security-Policy"] = "sandbox";
            return File(file.Content, file.ContentType, enableRangeProcessing: true);
        }
        return File(file.Content, file.ContentType, file.FileName, enableRangeProcessing: true);
    }

    [HttpDelete("files/{fileId:int}")]
    public async Task<IActionResult> Delete(int fileId, CancellationToken ct)
    {
        if (!await _access.CanAccessFileAsync(User, fileId, ct)) return Forbid();
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        var result = await _files.DeleteAsync(fileId, userId, User.IsInRole("Admin"), ct);
        return result switch
        {
            FileDeleteResult.Deleted => NoContent(),
            FileDeleteResult.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = "Only the uploader or an admin can delete this file." }),
            _ => NotFound(new { message = "File not found." })
        };
    }
}
