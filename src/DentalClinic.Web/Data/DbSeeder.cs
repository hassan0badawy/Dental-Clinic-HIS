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
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        await db.Database.MigrateAsync();

        if (!await db.Users.AnyAsync())
        {
            var staffPassword = configuration["SeedAccounts:StaffPassword"];
            var adminPassword = configuration["SeedAccounts:AdminPassword"];
            if (string.IsNullOrWhiteSpace(staffPassword) || string.IsNullOrWhiteSpace(adminPassword))
            {
                throw new InvalidOperationException(
                    "Configure SeedAccounts:StaffPassword and SeedAccounts:AdminPassword in .NET User Secrets before initializing an empty database.");
            }

            var staffUser = new User
            {
                FullName = "Clinic Receptionist",
                Email = "staff@example.test",
                Role = Role.Staff,
                IsActive = true
            };
            staffUser.PasswordHash = hasher.HashPassword(staffUser, staffPassword);

            var adminUser = new User
            {
                FullName = "Clinic Admin",
                Email = "admin@example.test",
                Role = Role.Admin,
                IsActive = true
            };
            adminUser.PasswordHash = hasher.HashPassword(adminUser, adminPassword);

            db.Users.AddRange(staffUser, adminUser);
            await db.SaveChangesAsync();
        }
    }
}