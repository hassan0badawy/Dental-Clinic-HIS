using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

/// <summary>
/// Admin-only endpoints for creating and managing Doctor and Staff accounts.
/// </summary>
[ApiController]
[Route("api/users")]
[Authorize(Policy = "AdminOnly")]
public class UsersController : ControllerBase
{
    private readonly UserManagementService _userManagementService;

    public UsersController(UserManagementService userManagementService)
    {
        _userManagementService = userManagementService;
    }

    [HttpPost]
    public async Task<ActionResult<StaffUserResponse>> Create(
        [FromBody] CreateStaffUserRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await _userManagementService.CreateStaffAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.UserId }, created);
        }
        catch (StaffValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
        catch (StaffEmailConflictException exception)
        {
            return Conflict(new { message = exception.Message, errors = new { email = new[] { exception.Message } } });
        }
        catch (DoctorConflictException exception)
        {
            return Conflict(new { message = exception.Message, errors = new Dictionary<string, string[]> { [exception.Field] = [exception.Message] } });
        }
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StaffUserResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var users = await _userManagementService.GetAllStaffAsync(cancellationToken);
        return Ok(users);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<StaffUserResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var user = await _userManagementService.GetStaffByIdAsync(id, cancellationToken);
        return user is null ? NotFound() : Ok(user);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<StaffUserResponse>> Update(
        int id,
        [FromBody] UpdateStaffUserRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _userManagementService.UpdateStaffAsync(id, request, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (StaffValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
        catch (StaffEmailConflictException exception)
        {
            return Conflict(new { message = exception.Message, errors = new { email = new[] { exception.Message } } });
        }
        catch (DoctorConflictException exception)
        {
            return Conflict(new { message = exception.Message, errors = new Dictionary<string, string[]> { [exception.Field] = [exception.Message] } });
        }
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<StaffUserResponse>> UpdateStatus(
        int id,
        [FromBody] UpdateUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _userManagementService.SetStaffStatusAsync(
            id,
            request.IsActive!.Value,
            cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }
}
