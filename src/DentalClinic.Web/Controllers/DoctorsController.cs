// STAND-IN for P1's work (local testing only): the doctor list used by the visit form dropdown.
// (delete TEMP_DoctorsController.cs if you added it earlier)

using DentalClinic.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Route("api/doctors")]
[Authorize]
public class DoctorsController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public DoctorsController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET /api/doctors -> [{ doctorId, fullName, specialty }]
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var doctors = await _db.Doctors
            .AsNoTracking()
            .Where(d => d.User!.IsActive)
            .OrderBy(d => d.User!.FullName)
            .Select(d => new { doctorId = d.DoctorId, fullName = d.User!.FullName, specialty = d.Specialty })
            .ToListAsync(ct);

        return Ok(doctors);
    }
}