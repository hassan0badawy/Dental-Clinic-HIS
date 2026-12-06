// OWNER: P1 - byms accounts gahza (admin w staff) 3ala database fadya

using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        await db.Database.MigrateAsync();

        if (!await db.Users.AnyAsync())
        {
            var staffUser = new User
            {
                FullName = "Clinic Receptionist",
                Email = "staff@example.test",
                Role = Role.Staff,
                IsActive = true
            };
            staffUser.PasswordHash = hasher.HashPassword(staffUser, "Staff@123");

            var adminUser = new User
            {
                FullName = "Clinic Admin",
                Email = "admin@example.test",
                Role = Role.Admin,
                IsActive = true
            };
            adminUser.PasswordHash = hasher.HashPassword(adminUser, "Admin@123");

            db.Users.AddRange(staffUser, adminUser);
            await db.SaveChangesAsync();
        }
    }
}