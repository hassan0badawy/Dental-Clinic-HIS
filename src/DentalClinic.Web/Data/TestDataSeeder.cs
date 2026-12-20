// TEMP - local testing only, do NOT commit.
// Creates a test doctor if there are none:  doctor@example.test  /  Doctor@12345

using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Data;

public static class TestDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        if (await db.Doctors.AnyAsync()) return;

        var email = "doctor@example.test";
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user is null)
        {
            user = new User { FullName = "Sara Hassan", Email = email, Role = Role.Doctor, IsActive = true };
            user.PasswordHash = hasher.HashPassword(user, "Doctor@12345");
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        db.Doctors.Add(new Doctor { UserId = user.UserId, Specialty = "General Dentistry", Bio = "Test doctor" });
        await db.SaveChangesAsync();
    }
}
