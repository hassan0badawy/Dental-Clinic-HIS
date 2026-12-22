// OWNER: P5 - unit tests (kol wa7ed yeddef tests lel service bta3o)

using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace DentalClinic.Tests;

public sealed class SampleTests
{
    [Fact]
    public async Task PhotoStorage_SavesJpegWithRandomName_AndDeletesIt()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var service = CreatePhotoService(root);
            var photo = CreatePhoto([0xFF, 0xD8, 0xFF, 0x01], "patient.jpg", "image/jpeg");

            var path = await service.SaveAsync(photo);

            var savedPath = Assert.IsType<string>(path);
            Assert.StartsWith("/uploads/patients/", savedPath);
            var fileName = Path.GetFileName(savedPath);
            Assert.NotEqual("patient.jpg", fileName);
            Assert.True(Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out _));
            Assert.True(File.Exists(Path.Combine(root, "uploads", "patients", fileName)));

            service.Delete(savedPath);
            Assert.False(File.Exists(Path.Combine(root, "uploads", "patients", fileName)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task PhotoStorage_RejectsRenamedTextFile()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var service = CreatePhotoService(root);
            var photo = CreatePhoto("not an image"u8.ToArray(), "renamed.jpg", "image/jpeg");

            var exception = await Assert.ThrowsAsync<PatientValidationException>(
                () => service.SaveAsync(photo));

            Assert.Contains("Photo", exception.Errors.Keys);
            var uploadDirectory = Path.Combine(root, "uploads", "patients");
            Assert.False(Directory.Exists(uploadDirectory));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task PhotoStorage_RejectsUnsupportedExtensionAndMismatchedContentType()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var service = CreatePhotoService(root);
            var unsupported = CreatePhoto([0xFF, 0xD8, 0xFF], "patient.gif", "image/gif");
            var mismatched = CreatePhoto([0xFF, 0xD8, 0xFF], "patient.jpg", "image/png");

            await Assert.ThrowsAsync<PatientValidationException>(() => service.SaveAsync(unsupported));
            await Assert.ThrowsAsync<PatientValidationException>(() => service.SaveAsync(mismatched));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task PhotoStorage_RejectsFilesLargerThanTwoMegabytes()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var service = CreatePhotoService(root);
            var bytes = new byte[PhotoStorageService.MaxFileSize + 1];
            bytes[0] = 0xFF;
            bytes[1] = 0xD8;
            bytes[2] = 0xFF;
            var photo = CreatePhoto(bytes, "large.jpg", "image/jpeg");

            var exception = await Assert.ThrowsAsync<PatientValidationException>(
                () => service.SaveAsync(photo));

            Assert.Contains("2 MB", exception.Message);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void PatientRequestValidation_RejectsInvalidNamePhoneAndDate()
    {
        var request = new CreatePatientRequest
        {
            FullName = " ",
            DateOfBirth = DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
            Phone = "call me"
        };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(request.FullName)));
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(request.DateOfBirth)));
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(request.Phone)));
    }

    [Fact]
    public void PatientRequestValidation_RejectsMalformedEmail()
    {
        var request = new CreatePatientRequest
        {
            FullName = "Valid Name",
            DateOfBirth = new DateOnly(2000, 1, 1),
            Phone = "01012345678",
            Email = "not-an-email"
        };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(request.Email)));
    }

    private static PhotoStorageService CreatePhotoService(string root)
    {
        var environment = new TestWebHostEnvironment
        {
            ContentRootPath = root,
            WebRootPath = root
        };
        return new PhotoStorageService(environment);
    }

    private static IFormFile CreatePhoto(byte[] bytes, string fileName, string contentType)
    {
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, stream.Length, "Photo", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "DentalClinic.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = string.Empty;
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
