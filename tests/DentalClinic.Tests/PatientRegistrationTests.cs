// OWNER: P3 - unit tests for CreatePatientRequest DTO & PatientRegistrationService

using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DentalClinic.Tests;

[TestClass]
public class PatientRegistrationTests
{
    private string _tempWebRoot = null!;
    private PhotoStorageService _photoStorage = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempWebRoot = Path.Combine(Path.GetTempPath(), $"dentalclinic-reg-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempWebRoot);
        _photoStorage = new PhotoStorageService(new StubEnv(_tempWebRoot));
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempWebRoot))
            Directory.Delete(_tempWebRoot, recursive: true);
    }

    private static ApplicationDbContext CreateUnusedDbContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_unit_test_db")
            .Options;
        return new ApplicationDbContext(options);
    }

    private static List<ValidationResult> ValidateDto(CreatePatientRequest dto)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(dto, new ValidationContext(dto), results, validateAllProperties: true);
        return results;
    }

    [TestMethod]
    public void CreatePatientRequest_ValidData_PassesValidation()
    {
        var dto = new CreatePatientRequest
        {
            FullName = "Ahmed Hassan",
            DateOfBirth = new DateOnly(1998, 5, 14),
            Gender = "Male",
            Phone = "01012345678",
            Email = "ahmed@example.com",
            Address = "123 Tahrir St, Cairo"
        };

        var errors = ValidateDto(dto);
        Assert.AreEqual(0, errors.Count);
    }

    [TestMethod]
    public void CreatePatientRequest_MissingFullName_FailsValidation()
    {
        var dto = new CreatePatientRequest
        {
            FullName = "",
            DateOfBirth = new DateOnly(1998, 5, 14),
            Phone = "01012345678"
        };

        var errors = ValidateDto(dto);
        Assert.IsTrue(errors.Any(e => e.MemberNames.Contains(nameof(CreatePatientRequest.FullName))));
    }

    [TestMethod]
    public void CreatePatientRequest_MissingDateOfBirth_FailsValidation()
    {
        var dto = new CreatePatientRequest
        {
            FullName = "Ahmed Hassan",
            DateOfBirth = null,
            Phone = "01012345678"
        };

        var errors = ValidateDto(dto);
        Assert.IsTrue(errors.Any(e => e.MemberNames.Contains(nameof(CreatePatientRequest.DateOfBirth))));
    }

    [TestMethod]
    public void CreatePatientRequest_MissingPhone_FailsValidation()
    {
        var dto = new CreatePatientRequest
        {
            FullName = "Ahmed Hassan",
            DateOfBirth = new DateOnly(1998, 5, 14),
            Phone = ""
        };

        var errors = ValidateDto(dto);
        Assert.IsTrue(errors.Any(e => e.MemberNames.Contains(nameof(CreatePatientRequest.Phone))));
    }

    [TestMethod]
    public void CreatePatientRequest_InvalidEmail_FailsValidation()
    {
        var dto = new CreatePatientRequest
        {
            FullName = "Ahmed Hassan",
            DateOfBirth = new DateOnly(1998, 5, 14),
            Phone = "01012345678",
            Email = "not-an-email"
        };

        var errors = ValidateDto(dto);
        Assert.IsTrue(errors.Any(e => e.MemberNames.Contains(nameof(CreatePatientRequest.Email))));
    }

    [TestMethod]
    public async Task RegisterAsync_ShortFullName_Returns400()
    {
        using var db = CreateUnusedDbContext();
        var service = new PatientRegistrationService(db, _photoStorage);

        var result = await service.RegisterAsync(new CreatePatientRequest
        {
            FullName = "A",
            DateOfBirth = new DateOnly(1998, 5, 14),
            Phone = "01012345678"
        });

        Assert.IsFalse(result.Success);
        Assert.AreEqual(StatusCodes.Status400BadRequest, result.StatusCode);
    }

    [TestMethod]
    public async Task RegisterAsync_NullDateOfBirth_Returns400()
    {
        using var db = CreateUnusedDbContext();
        var service = new PatientRegistrationService(db, _photoStorage);

        var result = await service.RegisterAsync(new CreatePatientRequest
        {
            FullName = "Ahmed Hassan",
            DateOfBirth = null,
            Phone = "01012345678"
        });

        Assert.IsFalse(result.Success);
        Assert.AreEqual(StatusCodes.Status400BadRequest, result.StatusCode);
    }

    [TestMethod]
    public async Task RegisterAsync_FutureDateOfBirth_Returns400()
    {
        using var db = CreateUnusedDbContext();
        var service = new PatientRegistrationService(db, _photoStorage);

        var result = await service.RegisterAsync(new CreatePatientRequest
        {
            FullName = "Ahmed Hassan",
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
            Phone = "01012345678"
        });

        Assert.IsFalse(result.Success);
        Assert.AreEqual(StatusCodes.Status400BadRequest, result.StatusCode);
    }

    [TestMethod]
    public async Task RegisterAsync_DateOfBirthBefore1900_Returns400()
    {
        using var db = CreateUnusedDbContext();
        var service = new PatientRegistrationService(db, _photoStorage);

        var result = await service.RegisterAsync(new CreatePatientRequest
        {
            FullName = "Ahmed Hassan",
            DateOfBirth = new DateOnly(1899, 12, 31),
            Phone = "01012345678"
        });

        Assert.IsFalse(result.Success);
        Assert.AreEqual(StatusCodes.Status400BadRequest, result.StatusCode);
    }

    [TestMethod]
    public async Task RegisterAsync_GenderExceeding10Chars_Returns400()
    {
        using var db = CreateUnusedDbContext();
        var service = new PatientRegistrationService(db, _photoStorage);

        var result = await service.RegisterAsync(new CreatePatientRequest
        {
            FullName = "Ahmed Hassan",
            DateOfBirth = new DateOnly(1998, 5, 14),
            Phone = "01012345678",
            Gender = "PreferNotToSay"
        });

        Assert.IsFalse(result.Success);
        Assert.AreEqual(StatusCodes.Status400BadRequest, result.StatusCode);
    }

    [TestMethod]
    public async Task RegisterAsync_InvalidPhoto_Returns400AndSavesNoFile()
    {
        using var db = CreateUnusedDbContext();
        var service = new PatientRegistrationService(db, _photoStorage);
        var fakeBytes = "not a png"u8.ToArray();
        var fakePhoto = new FormFile(new MemoryStream(fakeBytes), 0, fakeBytes.Length, "photo", "fake.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };

        var result = await service.RegisterAsync(new CreatePatientRequest
        {
            FullName = "Ahmed Hassan",
            DateOfBirth = new DateOnly(1998, 5, 14),
            Phone = "01012345678",
            Email = null,
            Photo = fakePhoto
        });

        Assert.IsFalse(result.Success);
        Assert.AreEqual(StatusCodes.Status400BadRequest, result.StatusCode);
        var uploadsDir = Path.Combine(_tempWebRoot, "uploads", "patients");
        Assert.IsFalse(Directory.Exists(uploadsDir) && Directory.GetFiles(uploadsDir).Length > 0);
    }

    private sealed class StubEnv(string webRootPath) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = webRootPath;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "DentalClinic.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = webRootPath;
        public string EnvironmentName { get; set; } = "Development";
    }
}
