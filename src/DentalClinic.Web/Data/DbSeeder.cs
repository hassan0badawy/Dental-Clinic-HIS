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

        if (db.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }

        var staffEmail = "staff@example.test";
        var adminEmail = "admin@example.test";

        var hasStaff = await db.Users.AnyAsync(u => u.Email.ToLower() == staffEmail);
        var hasAdmin = await db.Users.AnyAsync(u => u.Role == Role.Admin || u.Email.ToLower() == adminEmail);

        if (!hasStaff)
        {
            var staffPassword = configuration["SeedAccounts:StaffPassword"];
            if (string.IsNullOrWhiteSpace(staffPassword))
            {
                throw new InvalidOperationException(
                    "Configure SeedAccounts:StaffPassword in .NET User Secrets before seeding the initial staff account.");
            }

            var staffUser = new User
            {
                FullName = "Clinic Receptionist",
                Email = staffEmail,
                Role = Role.Staff,
                IsActive = true
            };
            staffUser.PasswordHash = hasher.HashPassword(staffUser, staffPassword);
            db.Users.Add(staffUser);
        }

        if (!hasAdmin)
        {
            var adminPassword = configuration["SeedAccounts:AdminPassword"];
            if (string.IsNullOrWhiteSpace(adminPassword))
            {
                throw new InvalidOperationException(
                    "Configure SeedAccounts:AdminPassword in .NET User Secrets before seeding the initial admin account.");
            }

            var adminUser = new User
            {
                FullName = "Clinic Admin",
                Email = adminEmail,
                Role = Role.Admin,
                IsActive = true
            };
            adminUser.PasswordHash = hasher.HashPassword(adminUser, adminPassword);
            db.Users.Add(adminUser);
        }

        if (!hasStaff || !hasAdmin)
        {
            await db.SaveChangesAsync();
        }
    }
}