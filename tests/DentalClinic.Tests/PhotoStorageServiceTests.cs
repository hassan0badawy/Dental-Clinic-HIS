// OWNER: P3 - unit tests for PhotoStorageService

using DentalClinic.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DentalClinic.Tests;

[TestClass]
public class PhotoStorageServiceTests
{
    private string _tempWebRoot = null!;
    private PhotoStorageService _service = null!;

    private static readonly byte[] ValidJpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];
    private static readonly byte[] ValidPngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
    private static readonly byte[] ValidWebpBytes = [0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50];

    [TestInitialize]
    public void Setup()
    {
        _tempWebRoot = Path.Combine(Path.GetTempPath(), $"dentalclinic-photo-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempWebRoot);
        _service = new PhotoStorageService(new StubWebHostEnvironment(_tempWebRoot));
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempWebRoot))
            Directory.Delete(_tempWebRoot, recursive: true);
    }

    private static IFormFile CreateFormFile(byte[] bytes, string fileName, string contentType)
    {
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, bytes.Length, "photo", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    [TestMethod]
    public async Task SaveAsync_ValidJpeg_SavesFileAndReturnsRelativePath()
    {
        var file = CreateFormFile(ValidJpegBytes, "patient.jpg", "image/jpeg");

        var relativePath = await _service.SaveAsync(file)
            ?? throw new InvalidOperationException("A supplied photo should produce a stored path.");

        Assert.IsTrue(relativePath.StartsWith("/uploads/patients/"));
        Assert.IsTrue(relativePath.EndsWith(".jpg"));
        var savedFile = Path.Combine(_tempWebRoot, "uploads", "patients", Path.GetFileName(relativePath));
        Assert.IsTrue(File.Exists(savedFile));
    }

    [TestMethod]
    public async Task SaveAsync_ValidPng_SavesFileAndReturnsRelativePath()
    {
        var file = CreateFormFile(ValidPngBytes, "avatar.PNG", "image/png");

        var relativePath = await _service.SaveAsync(file)
            ?? throw new InvalidOperationException("A supplied photo should produce a stored path.");

        Assert.IsTrue(relativePath.StartsWith("/uploads/patients/"));
        Assert.IsTrue(relativePath.EndsWith(".png"));
        var savedFile = Path.Combine(_tempWebRoot, "uploads", "patients", Path.GetFileName(relativePath));
        Assert.IsTrue(File.Exists(savedFile));
    }

    [TestMethod]
    public async Task SaveAsync_ValidWebp_SavesFileAndReturnsRelativePath()
    {
        var file = CreateFormFile(ValidWebpBytes, "scan.webp", "image/webp");

        var relativePath = await _service.SaveAsync(file)
            ?? throw new InvalidOperationException("A supplied photo should produce a stored path.");

        Assert.IsTrue(relativePath.StartsWith("/uploads/patients/"));
        Assert.IsTrue(relativePath.EndsWith(".webp"));
        var savedFile = Path.Combine(_tempWebRoot, "uploads", "patients", Path.GetFileName(relativePath));
        Assert.IsTrue(File.Exists(savedFile));
    }

    [TestMethod]
    public async Task SaveAsync_EmptyFile_ThrowsValidationException()
    {
        var file = CreateFormFile([], "empty.jpg", "image/jpeg");

        await Assert.ThrowsExceptionAsync<PatientValidationException>(() => _service.SaveAsync(file));
    }

    [TestMethod]
    public async Task SaveAsync_Exceeds2MB_ThrowsValidationException()
    {
        var oversized = new byte[PhotoStorageService.MaxFileSize + 1];
        ValidJpegBytes.CopyTo(oversized, 0);
        var file = CreateFormFile(oversized, "huge.jpg", "image/jpeg");

        await Assert.ThrowsExceptionAsync<PatientValidationException>(() => _service.SaveAsync(file));
    }

    [TestMethod]
    public async Task SaveAsync_DisallowedExtension_ThrowsValidationException()
    {
        var file = CreateFormFile(ValidJpegBytes, "script.exe", "image/jpeg");

        await Assert.ThrowsExceptionAsync<PatientValidationException>(() => _service.SaveAsync(file));
    }

    [TestMethod]
    public async Task SaveAsync_DisallowedContentType_ThrowsValidationException()
    {
        var file = CreateFormFile(ValidJpegBytes, "photo.jpg", "text/plain");

        await Assert.ThrowsExceptionAsync<PatientValidationException>(() => _service.SaveAsync(file));
    }

    [TestMethod]
    public async Task SaveAsync_FakeImageMagicBytes_ThrowsValidationException()
    {
        var fakeBytes = "This is not a real JPEG file!"u8.ToArray();
        var file = CreateFormFile(fakeBytes, "fake.jpg", "image/jpeg");

        await Assert.ThrowsExceptionAsync<PatientValidationException>(() => _service.SaveAsync(file));
    }

    [TestMethod]
    public async Task DeletePhoto_ExistingFile_DeletesFileFromDisk()
    {
        var file = CreateFormFile(ValidPngBytes, "delete-me.png", "image/png");
        var relativePath = await _service.SaveAsync(file)
            ?? throw new InvalidOperationException("A supplied photo should produce a stored path.");
        var savedFile = Path.Combine(_tempWebRoot, "uploads", "patients", Path.GetFileName(relativePath));
        Assert.IsTrue(File.Exists(savedFile));

        _service.Delete(relativePath);

        Assert.IsFalse(File.Exists(savedFile));
    }

    [TestMethod]
    public void DeletePhoto_PathTraversalAttempt_DoesNotDeleteOutsideUploads()
    {
        var outsideFile = Path.Combine(_tempWebRoot, "secret.txt");
        File.WriteAllText(outsideFile, "keep me safe");

        _service.Delete("/uploads/patients/../../secret.txt");
        _service.Delete("/secret.txt");

        Assert.IsTrue(File.Exists(outsideFile));
    }

    private sealed class StubWebHostEnvironment(string webRootPath) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = webRootPath;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "DentalClinic.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = webRootPath;
        public string EnvironmentName { get; set; } = "Development";
    }
}
