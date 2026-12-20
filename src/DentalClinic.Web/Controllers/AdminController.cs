// OWNER: P5 - (Phase 2) Admin dashboard analytics and contact messages management APIs

using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = nameof(Role.Admin))]
public class AdminController : ControllerBase
{
    private readonly StatsService _statsService;
    private readonly ContactService _contactService;

    public AdminController(StatsService statsService, ContactService contactService)
    {
        _statsService = statsService;
        _contactService = contactService;
    }

    // ---------- Analytics ----------

    [HttpGet("stats")]
    public async Task<ActionResult<DashboardStatsResponse>> GetStats(
        [FromQuery] int months = 12,
        CancellationToken ct = default)
    {
        var stats = await _statsService.GetDashboardStatsAsync(months, ct);
        return Ok(stats);
    }

    [HttpGet("stats/appointments")]
    public async Task<ActionResult<IReadOnlyList<AppointmentStatusCountDto>>> GetAppointmentsByStatus(
        CancellationToken ct = default)
    {
        var data = await _statsService.GetAppointmentsByStatusAsync(ct);
        return Ok(data);
    }

    [HttpGet("stats/visits/monthly")]
    public async Task<ActionResult<IReadOnlyList<MonthlyVisitCountDto>>> GetCompletedVisitsPerMonth(
        [FromQuery] int months = 12,
        CancellationToken ct = default)
    {
        var data = await _statsService.GetCompletedVisitsPerMonthAsync(months, ct);
        return Ok(data);
    }

    [HttpGet("stats/doctors/workload")]
    public async Task<ActionResult<IReadOnlyList<DoctorWorkloadDto>>> GetDoctorWorkload(
        CancellationToken ct = default)
    {
        var data = await _statsService.GetDoctorWorkloadAsync(ct);
        return Ok(data);
    }

    // ---------- Contact Messages ----------

    [HttpGet("messages")]
    public async Task<ActionResult<PagedResult<ContactMessageResponse>>> GetMessages(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] bool? isRead = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        var result = await _contactService.GetPagedAsync(page, pageSize, isRead, search, ct);
        return Ok(result);
    }

    [HttpGet("messages/{id:int}")]
    public async Task<ActionResult<ContactMessageResponse>> GetMessageById(
        int id,
        CancellationToken ct = default)
    {
        var message = await _contactService.GetByIdAsync(id, ct);
        return message is null
            ? NotFound(new { message = "Contact message not found." })
            : Ok(message);
    }

    [HttpPatch("messages/{id:int}/read")]
    public async Task<ActionResult<ContactMessageResponse>> SetMessageReadStatus(
        int id,
        [FromBody] UpdateContactMessageReadRequest request,
        CancellationToken ct = default)
    {
        var updated = await _contactService.SetReadStatusAsync(id, request.IsRead!.Value, ct);
        return updated is null
            ? NotFound(new { message = "Contact message not found." })
            : Ok(updated);
    }

    [HttpDelete("messages/{id:int}")]
    public async Task<IActionResult> DeleteMessage(
        int id,
        CancellationToken ct = default)
    {
        var deleted = await _contactService.DeleteAsync(id, ct);
        return deleted
            ? NoContent()
            : NotFound(new { message = "Contact message not found." });
    }
}
