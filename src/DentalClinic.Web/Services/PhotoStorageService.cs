// OWNER: P3 - validate el sora (noo3 w hagm), save-ha, w delete-ha

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace DentalClinic.Web.Services;

public class PhotoStorageService
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

    private const string RelativeUploadsPrefix = "/uploads/patients/";

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    };

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    private readonly string _uploadsDirectory;

    public PhotoStorageService(IWebHostEnvironment env)
    {
        var webRootPath = string.IsNullOrWhiteSpace(env.WebRootPath)
            ? Path.Combine(env.ContentRootPath, "wwwroot")
            : env.WebRootPath;

        _uploadsDirectory = Path.GetFullPath(Path.Combine(webRootPath, "uploads", "patients"));
    }

    public async Task<string> SavePhotoAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        if (file.Length == 0)
            throw new ArgumentException("The uploaded photo is empty.");

        if (file.Length > MaxFileSizeBytes)
            throw new ArgumentException("Photo size must not exceed 5 MB.");

        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
            throw new ArgumentException("Only JPG, JPEG, PNG, and WEBP images are allowed.");

        if (string.IsNullOrWhiteSpace(file.ContentType) || !AllowedContentTypes.Contains(file.ContentType))
            throw new ArgumentException("Invalid image content type. Only JPG, PNG, and WEBP are allowed.");

        if (!await HasValidImageSignatureAsync(file, extension, cancellationToken))
            throw new ArgumentException("The uploaded file is not a valid image.");

        Directory.CreateDirectory(_uploadsDirectory);

        var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var fullPath = Path.Combine(_uploadsDirectory, fileName);

        await using (var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(stream, cancellationToken);
        }

        return $"{RelativeUploadsPrefix}{fileName}";
    }

    public void DeletePhoto(string? photoPath)
    {
        if (string.IsNullOrWhiteSpace(photoPath))
            return;

        if (!photoPath.StartsWith(RelativeUploadsPrefix, StringComparison.OrdinalIgnoreCase))
            return;

        var fileName = Path.GetFileName(photoPath);
        if (string.IsNullOrWhiteSpace(fileName))
            return;

        var fullPath = Path.GetFullPath(Path.Combine(_uploadsDirectory, fileName));
        if (!fullPath.StartsWith(_uploadsDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return;

        if (File.Exists(fullPath))
            File.Delete(fullPath);
    }

    private static async Task<bool> HasValidImageSignatureAsync(
        IFormFile file,
        string extension,
        CancellationToken cancellationToken)
    {
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var bytesRead = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);

        return extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => bytesRead >= 3
                && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,

            ".png" => bytesRead >= 8
                && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,

            ".webp" => bytesRead >= 12
                && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
                && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,

            _ => false
        };
    }
}
