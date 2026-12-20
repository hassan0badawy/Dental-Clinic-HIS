using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using DentalClinic.Web.Controllers;
using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DentalClinic.Tests;

public sealed class DoctorManagementTests
{
    private static DoctorService CreateServiceWithUnusedDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_unit_test_db")
            .Options;
        return new DoctorService(new ApplicationDbContext(options), new PasswordHasher<User>());
    }

    [Theory]
    [InlineData(nameof(DoctorsController.GetAll), "ClinicStaff")]
    [InlineData(nameof(DoctorsController.GetById), "ClinicStaff")]
    [InlineData(nameof(DoctorsController.GetAllForAdmin), "AdminOnly")]
    [InlineData(nameof(DoctorsController.GetByIdForAdmin), "AdminOnly")]
    [InlineData(nameof(DoctorsController.Create), "AdminOnly")]
    [InlineData(nameof(DoctorsController.UpdateByAdmin), "AdminOnly")]
    [InlineData(nameof(DoctorsController.GetMyProfile), "DoctorOnly")]
    [InlineData(nameof(DoctorsController.UpdateMyProfile), "DoctorOnly")]
    public void DoctorsController_EnforcesExpectedPolicies(string methodName, string expectedPolicy)
    {
        var method = typeof(DoctorsController).GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(method);

        var authorizeAttr = method!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .OfType<AuthorizeAttribute>()
            .FirstOrDefault();

        Assert.NotNull(authorizeAttr);
        Assert.Equal(expectedPolicy, authorizeAttr!.Policy);
    }

    [Fact]
    public void DoctorResponse_DoesNotExposeCalendarIdOrPasswordHash()
    {
        var propertyNames = typeof(DoctorResponse)
            .GetProperties()
            .Select(p => p.Name)
            .ToArray();

        Assert.DoesNotContain("CalendarId", propertyNames, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("PasswordHash", propertyNames, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password", propertyNames, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void AdminDoctorResponse_ExposesCalendarId_AndNotPasswordHash()
    {
        var propertyNames = typeof(AdminDoctorResponse)
            .GetProperties()
            .Select(p => p.Name)
            .ToArray();

        Assert.Contains("CalendarId", propertyNames, StringComparer.Ordinal);
        Assert.DoesNotContain("PasswordHash", propertyNames, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password", propertyNames, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void UpdateDoctorSelfProfileRequest_ContainsOnlySpecialtyAndBio()
    {
        var propertyNames = typeof(UpdateDoctorSelfProfileRequest)
            .GetProperties()
            .Select(p => p.Name)
            .OrderBy(n => n)
            .ToArray();

        Assert.Equal(["Bio", "Specialty"], propertyNames);
    }

    [Fact]
    public void CreateDoctorRequest_ValidatesRequiredFieldsAndEmail()
    {
        var request = new CreateDoctorRequest
        {
            FullName = "",
            Email = "invalid-email",
            Password = "123",
            Specialty = ""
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

    [Fact]
    public void UpdateDoctorSelfProfileRequest_ValidatesRequiredSpecialtyAndMaxLengths()
    {
        var request = new UpdateDoctorSelfProfileRequest
        {
            Specialty = new string('A', 101),
            Bio = new string('B', 1001)
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        Assert.False(isValid);
        Assert.Equal(2, results.Count);
    }

    [Fact]
    public async Task CreateDoctorAsync_RejectsShortPassword()
    {
        var service = CreateServiceWithUnusedDb();
        var request = new CreateDoctorRequest
        {
            FullName = "Dr. Test",
            Email = "dr.short@example.test",
            Password = "short",
            Specialty = "Orthodontics"
        };

        var ex = await Assert.ThrowsAsync<DoctorValidationException>(
            () => service.CreateDoctorAsync(request));

        Assert.Contains("password", ex.Errors.Keys);
    }

    [Fact]
    public async Task GetMyProfile_ReturnsUnauthorized_WhenNameIdentifierClaimMissing()
    {
        var controller = new DoctorsController(CreateServiceWithUnusedDb())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity())
                }
            }
        };

        var result = await controller.GetMyProfile(CancellationToken.None);
        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task UpdateMyProfile_ReturnsUnauthorized_WhenNameIdentifierClaimInvalid()
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "not-an-int")], "CookieAuth");
        var controller = new DoctorsController(CreateServiceWithUnusedDb())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            }
        };

        var result = await controller.UpdateMyProfile(
            new UpdateDoctorSelfProfileRequest { Specialty = "Endodontics", Bio = "Bio" },
            CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }
}
