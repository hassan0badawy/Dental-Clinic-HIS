using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DentalClinic.Tests;

public sealed class ContactServiceValidationTests
{
    private static ContactService CreateServiceWithUnusedDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_unit_test_db")
            .Options;
        return new ContactService(new ApplicationDbContext(options));
    }

    [Fact]
    public void ContactRequest_PassesValidation_WhenValid()
    {
        var request = new ContactRequest
        {
            FullName = "Mona Ali",
            Email = "mona@example.test",
            Phone = "01001234567",
            Subject = "Teeth Whitening Inquiry",
            Message = "Hello, I would like to know more about teeth whitening prices."
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        Assert.True(isValid);
        Assert.Empty(results);
    }

    [Fact]
    public void ContactRequest_FailsValidation_WhenRequiredFieldsInvalid()
    {
        var request = new ContactRequest
        {
            FullName = "",
            Email = "not-an-email",
            Message = "short"
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        Assert.False(isValid);
        Assert.True(results.Count >= 3);
    }

    [Fact]
    public async Task CreateAsync_ThrowsContactValidationException_ForWhitespaceAndInvalidFields()
    {
        var service = CreateServiceWithUnusedDb();
        var request = new ContactRequest
        {
            FullName = "   ",
            Email = "bad-email",
            Message = "   hi   "
        };

        var ex = await Assert.ThrowsAsync<ContactValidationException>(
            () => service.CreateAsync(request));

        Assert.Contains("fullName", ex.Errors.Keys);
        Assert.Contains("email", ex.Errors.Keys);
        Assert.Contains("message", ex.Errors.Keys);
    }

    [Fact]
    public async Task CreateAsync_ThrowsContactValidationException_ForOverlongOptionalFields()
    {
        var service = CreateServiceWithUnusedDb();
        var request = new ContactRequest
        {
            FullName = "Mona Ali",
            Email = "mona@example.test",
            Phone = new string('1', 21),
            Subject = new string('s', 151),
            Message = "This is a valid inquiry message."
        };

        var ex = await Assert.ThrowsAsync<ContactValidationException>(
            () => service.CreateAsync(request));

        Assert.Contains("phone", ex.Errors.Keys);
        Assert.Contains("subject", ex.Errors.Keys);
    }
}
