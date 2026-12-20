// OWNER: P5 - (Phase 2) Public contact form endpoint

using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Route("api/contact")]
public class ContactController : ControllerBase
{
    private readonly ContactService _contactService;

    public ContactController(ContactService contactService)
    {
        _contactService = contactService;
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<ContactMessageResponse>> Submit(
        [FromBody] ContactRequest request,
        CancellationToken ct)
    {
        try
        {
            var created = await _contactService.CreateAsync(request, ct);
            return Created($"/api/admin/messages/{created.ContactMessageId}", created);
        }
        catch (ContactValidationException ex)
        {
            return BadRequest(new { message = ex.Message, errors = ex.Errors });
        }
    }
}
