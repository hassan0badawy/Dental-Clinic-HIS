using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Controllers;
using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DentalClinic.Tests;

public sealed class UserManagementTests
{
    private static UserManagementService CreateServiceWithUnusedDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_unit_test_db")
            .Options;
        var db = new ApplicationDbContext(options);
        var hasher = new PasswordHasher<User>();
        return new UserManagementService(db, hasher, new DoctorService(db, hasher));
    }

    [Fact]
    public void UsersController_RequiresAdminPolicy()
    {
        var authorizeAttr = typeof(UsersController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .OfType<AuthorizeAttribute>()
            .FirstOrDefault();

        Assert.NotNull(authorizeAttr);
        Assert.Equal("AdminOnly", authorizeAttr!.Policy);
    }

    [Fact]
    public void StaffUserResponse_DoesNotExposePasswordHash()
    {
        var propertyNames = typeof(StaffUserResponse)
            .GetProperties()
            .Select(p => p.Name)
            .ToArray();

        Assert.DoesNotContain("PasswordHash", propertyNames, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password", propertyNames, StringComparer.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Patient")]
    [InlineData("SuperUser")]
    [InlineData("")]
    public async Task CreateStaffAsync_RejectsDisallowedRoles(string role)
    {
        var service = CreateServiceWithUnusedDb();
        var request = new CreateStaffUserRequest
        {
            FullName = "Test User",
            Email = "test@example.test",
            Password = "Password@123",
            Role = role
        };

        var ex = await Assert.ThrowsAsync<StaffValidationException>(
            () => service.CreateStaffAsync(request));

        Assert.Contains("role", ex.Errors.Keys);
    }

    [Fact]
    public async Task CreateStaffAsync_RejectsShortPassword()
    {
        var service = CreateServiceWithUnusedDb();
        var request = new CreateStaffUserRequest
        {
            FullName = "Dr. Sara",
            Email = "sara@example.test",
            Password = "short",
            Role = "Doctor"
        };

        var ex = await Assert.ThrowsAsync<StaffValidationException>(
            () => service.CreateStaffAsync(request));

        Assert.Contains("password", ex.Errors.Keys);
    }

    [Fact]
    public void CreateStaffUserRequest_ValidatesEmailAndRequiredFields()
    {
        var request = new CreateStaffUserRequest
        {
            FullName = "",
            Email = "not-an-email",
            Password = "123",
            Role = ""
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        Assert.False(isValid);
        Assert.True(results.Count >= 4);
    }
}
