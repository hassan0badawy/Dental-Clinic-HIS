// OWNER: P1/P2 - el header el moshtarak (attributes + services), partial class

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using DentalClinic.Web.Services;

namespace DentalClinic.Web.Controllers;

[ApiController]
[Route("api/patients")]
[Authorize(Policy = "ClinicStaff")]
public partial class PatientsController : ControllerBase
{
    private readonly PatientRegistrationService _registrationService;
    private readonly PatientManagementService _managementService;

    public PatientsController(
        PatientRegistrationService registrationService,
        PatientManagementService managementService)
    {
        _registrationService = registrationService;
        _managementService = managementService;
    }
}