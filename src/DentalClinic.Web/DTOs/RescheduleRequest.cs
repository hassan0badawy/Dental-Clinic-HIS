using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.DTOs;

public sealed class RescheduleRequest
{
    public DateTime StartTime { get; set; }

    [Range(15, 120)]
    public int? DurationMinutes { get; set; }
}
