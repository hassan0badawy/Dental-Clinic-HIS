using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Authorize(Roles = "Staff")]
[Route("api/follow-ups")]
public sealed class FollowUpsController(FollowUpService followUps) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetPending([FromQuery] int? patientId, CancellationToken ct)
    {
        var items = await followUps.GetPendingFollowUpsAsync(patientId, ct);
        return Ok(items);
    }
}
