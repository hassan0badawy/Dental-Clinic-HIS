using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.DTOs;

public sealed class UpdateUserStatusRequest
{
    [Required(ErrorMessage = "IsActive is required.")]
    public bool? IsActive { get; set; }
}
