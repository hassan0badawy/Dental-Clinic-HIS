// OWNER: P3 - validate el sora (noo3 w hagm), save-ha, w delete-ha

using DentalClinic.Web.DTOs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace DentalClinic.Web.Services;

public sealed class PhotoStorageService
{
    public const long MaxFileSize = 2 * 1024 * 1024;
    private const string PublicDirectory = "/uploads/patients/";
    private readonly string _uploadDirectory;

    public PhotoStorageService(IWebHostEnvironment environment)
    {
        var webRoot = string.IsNullOrWhiteSpace(environment.WebRootPath)
            ? Path.Combine(environment.ContentRootPath, "wwwroot")
            : environment.WebRootPath;
        _uploadDirectory = Path.Combine(webRoot, "uploads", "patients");
    }

    public async Task<string?> SaveAsync(IFormFile? file, CancellationToken cancellationToken = default)
    {
        if (file is null)
        {
            return null;
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var expectedContentType = extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };

        if (expectedContentType is null)
        {
            throw InvalidPhoto("Only JPG, JPEG, PNG, and WebP images are allowed.");
        }

        if (!string.Equals(file.ContentType, expectedContentType, StringComparison.OrdinalIgnoreCase))
        {
            throw InvalidPhoto("The photo extension and content type do not match.");
        }

        if (file.Length is <= 0 or > MaxFileSize)
        {
            throw InvalidPhoto("The photo must be between 1 byte and 2 MB.");
        }

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var bytesRead = 0;
        while (bytesRead < header.Length)
        {
            var read = await input.ReadAsync(header.AsMemory(bytesRead), cancellationToken);
            if (read == 0)
            {
                break;
            }

            bytesRead += read;
        }

        if (!HasValidSignature(extension, header, bytesRead))
        {
            throw InvalidPhoto("The uploaded file is not a valid image of the selected type.");
        }

        Directory.CreateDirectory(_uploadDirectory);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var destination = Path.Combine(_uploadDirectory, fileName);
        var createdFile = false;
        try
        {
            await using var output = new FileStream(
                destination,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);
            createdFile = true;
            await output.WriteAsync(header.AsMemory(0, bytesRead), cancellationToken);
            await input.CopyToAsync(output, cancellationToken);
        }
        catch
        {
            if (createdFile && File.Exists(destination))
            {
                File.Delete(destination);
            }

            throw;
        }

        return PublicDirectory + fileName;
    }

    public void Delete(string? photoPath)
    {
        if (string.IsNullOrWhiteSpace(photoPath))
        {
            return;
        }

        var normalizedPath = photoPath.Replace('\\', '/');
        if (!normalizedPath.StartsWith(PublicDirectory, StringComparison.Ordinal))
        {
            return;
        }

        var fileName = normalizedPath[PublicDirectory.Length..];
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (fileName.Contains('/') || fileName.Contains(':') ||
            !Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out _) ||
            extension is not (".jpg" or ".jpeg" or ".png" or ".webp"))
        {
            return;
        }

        var target = Path.GetFullPath(Path.Combine(_uploadDirectory, fileName));
        var uploadRoot = Path.GetFullPath(_uploadDirectory) + Path.DirectorySeparatorChar;
        if (!target.StartsWith(uploadRoot, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (File.Exists(target))
        {
            File.Delete(target);
        }
    }

    private static bool HasValidSignature(string extension, byte[] header, int bytesRead) =>
        extension switch
        {
            ".jpg" or ".jpeg" =>
                bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" =>
                bytesRead >= 8 &&
                header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".webp" =>
                bytesRead >= 12 &&
                header.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
                header.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };

    private static PatientValidationException InvalidPhoto(string message) =>
        new(new Dictionary<string, string[]> { ["Photo"] = [message] }, message);
}
