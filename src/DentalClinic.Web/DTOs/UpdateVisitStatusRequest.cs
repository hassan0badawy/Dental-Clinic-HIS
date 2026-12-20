using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.DTOs;

public class UpdateVisitStatusRequest
{
    public VisitStatus Status { get; set; }
}
