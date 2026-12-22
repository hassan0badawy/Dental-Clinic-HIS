using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DentalClinic.Tests;

public sealed class PhoneValidationTests
{
    public static TheoryData<string, string> ValidPhones => new()
    {
        { "01012345678", "01012345678" },
        { "01112345678", "01112345678" },
        { "01212345678", "01212345678" },
        { "01512345678", "01512345678" },
        { "+201012345678", "01012345678" },
        { "+20 100 123 4567", "01001234567" },
        { "+20 (10) 12345678", "01012345678" },
        { "00201001234567", "01001234567" },
        { "0100-123-4567", "01001234567" }
    };

    public static TheoryData<string> InvalidPhones => new()
    {
        "01312345678",
        "0101234567",
        "010123456789",
        "555-0100",
        "call me",
        "010+12345678",
        new string('0', 21)
    };

    [Theory]
    [MemberData(nameof(ValidPhones))]
    public void ValidEgyptianMobileNumbers_PassAndNormalize(string raw, string expectedNormalized)
    {
        Assert.True(ValidEgyptianPhoneAttribute.IsValid(raw));
        Assert.Equal(expectedNormalized, ValidEgyptianPhoneAttribute.Normalize(raw));
    }

    [Theory]
    [MemberData(nameof(InvalidPhones))]
    public void InvalidPhones_AreRejectedAcrossAllRequestDtos(string invalidPhone)
    {
        Assert.False(ValidEgyptianPhoneAttribute.IsValid(invalidPhone));

        AssertInvalidPhone(new CreatePatientRequest
        {
            FullName = "Valid Name",
            DateOfBirth = new DateOnly(2000, 1, 1),
            Phone = invalidPhone,
            Email = "patient@example.test"
        });

        AssertInvalidPhone(new PatientPortalSignUpRequest
        {
            FullName = "Valid Name",
            DateOfBirth = new DateOnly(2000, 1, 1),
            Phone = invalidPhone,
            Email = "patient@example.test",
            Gender = "Male"
        });

        AssertInvalidPhone(new CreateStaffUserRequest
        {
            FullName = "Valid Staff",
            Email = "staff@example.test",
            Password = "Password@123",
            Role = "Staff",
            Phone = invalidPhone
        });

        AssertInvalidPhone(new CreateDoctorRequest
        {
            FullName = "Dr. Valid",
            Email = "doc@example.test",
            Password = "Password@123",
            Specialty = "General",
            Phone = invalidPhone
        });

        AssertInvalidPhone(new UpdateOwnProfileRequest
        {
            FullName = "Admin User",
            Phone = invalidPhone
        });

        AssertInvalidPhone(new ContactRequest
        {
            FullName = "Visitor Name",
            Email = "visitor@example.test",
            Phone = invalidPhone,
            Message = "Valid message body text."
        });
    }

    [Fact]
    public async Task ContactService_RejectsInvalidEgyptianPhone()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_unit_test_db")
            .Options;
        var service = new ContactService(new ApplicationDbContext(options));

        var ex = await Assert.ThrowsAsync<ContactValidationException>(() =>
            service.CreateAsync(new ContactRequest
            {
                FullName = "Visitor Name",
                Email = "visitor@example.test",
                Phone = "555-0100",
                Message = "This is a valid inquiry message."
            }));

        Assert.Contains("phone", ex.Errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void OptionalPhoneFields_StillAllowEmptyValues(string? emptyPhone)
    {
        AssertValid(new CreateStaffUserRequest
        {
            FullName = "Valid Staff",
            Email = "staff@example.test",
            Password = "Password@123",
            Role = "Staff",
            Phone = emptyPhone
        });

        AssertValid(new CreateDoctorRequest
        {
            FullName = "Dr. Valid",
            Email = "doc@example.test",
            Password = "Password@123",
            Specialty = "General",
            Phone = emptyPhone
        });

        AssertValid(new UpdateOwnProfileRequest
        {
            FullName = "Admin User",
            Phone = emptyPhone
        });

        AssertValid(new ContactRequest
        {
            FullName = "Visitor Name",
            Email = "visitor@example.test",
            Phone = emptyPhone,
            Message = "Valid message body text."
        });
    }

    private static void AssertInvalidPhone(object request)
    {
        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, r => r.MemberNames.Contains("Phone"));
    }

    private static void AssertValid(object request)
    {
        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        Assert.True(valid);
        Assert.Empty(results);
    }
}
