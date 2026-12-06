using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.Models
{
    public class User
    {
        [Key]
        public int UserId { get; set; }

        //[Required, MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        //[Required, MaxLength(100)]
        public string Email { get; set; } = string.Empty;

        //[MaxLength(20)]
        public string? Phone { get; set; }

        //[MaxLength(255)]
        public string? Address { get; set; }

        //[Required, MaxLength(255)]
        public string PasswordHash { get; set; } = string.Empty;

        //[Required]
        public Role Role { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}