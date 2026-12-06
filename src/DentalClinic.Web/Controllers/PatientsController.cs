// OWNER: P1/P2 - el header el moshtarak (attributes + services), partial class

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Route("api/patients")]
[Authorize]
public partial class PatientsController : ControllerBase
{
}