// OWNER: P4 - (Phase 2) upload / list / download / delete patient files (scans, reports, referrals) with checks
//
// How it works:
//   * The file itself is saved in the NON-public "storage" folder (not wwwroot) under a random GUID name.
//   * The database row (PatientFile) keeps the original name, type, size, the patient, and who uploaded it.
//   * The only way to read a file is FilesController, which checks the signed-in user's role first.

using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DentalClinic.Web.Services;

// A stored file opened for download (the controller streams it to the browser)
public sealed record StoredFileContent(Stream Content, string ContentType, string FileName);

public enum FileDeleteResult
{
    Deleted,
    NotFound,
    Forbidden
}

public sealed class FileValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public FileValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("Please correct the submitted fields.")
    {
        Errors = errors;
    }
}

public sealed class FileService
{
    public const long MaxFileSize = 10 * 1024 * 1024;

    // extension -> the content type the browser must send for it
    private static readonly Dictionary<string, string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp"
    };

    private readonly ApplicationDbContext _db;
    private readonly string _storageDirectory;
    private readonly ILogger<FileService> _logger;

    public FileService(ApplicationDbContext db, IWebHostEnvironment environment, ILogger<FileService> logger)
    {
        _db = db;
        _storageDirectory = Path.Combine(environment.ContentRootPath, "storage");
        _logger = logger;
    }

    // ---------- Reading ----------

    // The patient's files, newest first. Returns null if the patient does not exist.
    public async Task<List<PatientFileResponse>?> ListForPatientAsync(int patientId, CancellationToken ct = default)
    {
        if (!await _db.Patients.AnyAsync(p => p.PatientId == patientId, ct))
            return null;

        var files = await _db.PatientFiles
            .AsNoTracking()
            .Include(f => f.UploadedBy)
            .Where(f => f.PatientId == patientId)
            .OrderByDescending(f => f.UploadedAt)
            .ThenByDescending(f => f.PatientFileId)
            .ToListAsync(ct);

        return files
            .Select(f => PatientFileResponse.FromEntity(f, f.UploadedBy?.FullName))
            .ToList();
    }

    // Opens the stored file. Returns null if the record or the file on disk is missing.
    public async Task<StoredFileContent?> OpenAsync(int fileId, CancellationToken ct = default)
    {
        var record = await _db.PatientFiles
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.PatientFileId == fileId, ct);
        return OpenRecord(record);
    }

    public async Task<StoredFileContent?> OpenForPatientAsync(
        int patientId,
        int fileId,
        CancellationToken ct = default)
    {
        var record = await _db.PatientFiles
            .AsNoTracking()
            .FirstOrDefaultAsync(
                file => file.PatientFileId == fileId && file.PatientId == patientId,
                ct);
        return OpenRecord(record);
    }

    private StoredFileContent? OpenRecord(PatientFile? record)
    {
        if (record is null) return null;

        var path = ResolvePath(record.StoredFileName);
        if (path is null || !File.Exists(path)) return null;

        var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 81920, useAsync: true);
        return new StoredFileContent(stream, record.ContentType, record.OriginalFileName);
    }

    // ---------- Writing ----------

    // Validates and saves the file. Returns null if the patient does not exist.
    // Throws FileValidationException when the file or the form fields are not acceptable.
    public async Task<PatientFileResponse?> UploadAsync(
        int patientId,
        UploadPatientFileRequest request,
        int? uploadedByUserId,
        CancellationToken ct = default)
    {
        if (!await _db.Patients.AnyAsync(p => p.PatientId == patientId, ct))
            return null;

        var file = request.File ?? throw Invalid("File", "Please choose a file to upload.");

        var name = CleanFileName(file.FileName);
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (name.Length == 0 || !AllowedTypes.TryGetValue(extension, out var expectedContentType))
            throw Invalid("File", "Only PDF, JPG, PNG, and WebP files are allowed.");

        if (!string.Equals(file.ContentType, expectedContentType, StringComparison.OrdinalIgnoreCase))
            throw Invalid("File", "The file extension and content type do not match.");

        if (file.Length is <= 0 or > MaxFileSize)
            throw Invalid("File", "The file must be between 1 byte and 10 MB.");

        if (name.Length > 255)
            name = name[..(255 - extension.Length)] + extension;

        if (request.VisitId is int visitId &&
            !await _db.Visits.AnyAsync(v => v.VisitId == visitId && v.PatientId == patientId, ct))
        {
            throw Invalid("VisitId", "Visit not found for this patient.");
        }

        // Read the first bytes and compare them with the real signature of the claimed type,
        // so a renamed .exe (or anything else) cannot be uploaded as "report.pdf".
        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var bytesRead = 0;
        while (bytesRead < header.Length)
        {
            var read = await input.ReadAsync(header.AsMemory(bytesRead), ct);
            if (read == 0) break;
            bytesRead += read;
        }

        if (!HasValidSignature(extension, header, bytesRead))
            throw Invalid("File", "The uploaded file is not a valid file of the selected type.");

        // the uploader must still be a real account (otherwise keep the file but leave "uploaded by" empty)
        string? uploaderName = null;
        if (uploadedByUserId is int userId)
        {
            uploaderName = await _db.Users
                .AsNoTracking()
                .Where(u => u.UserId == userId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(ct);
            if (uploaderName is null) uploadedByUserId = null;
        }

        Directory.CreateDirectory(_storageDirectory);
        var storedName = $"{Guid.NewGuid():N}{extension}";
        var destination = Path.Combine(_storageDirectory, storedName);

        var createdFile = false;
        try
        {
            await using (var output = new FileStream(
                destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 81920, useAsync: true))
            {
                createdFile = true;
                await output.WriteAsync(header.AsMemory(0, bytesRead), ct);
                await input.CopyToAsync(output, ct);
            }

            var entity = new PatientFile
            {
                PatientId = patientId,
                VisitId = request.VisitId,
                Category = request.Category ?? FileCategory.Other,
                OriginalFileName = name,
                StoredFileName = storedName,
                ContentType = expectedContentType,
                SizeBytes = file.Length,
                Description = Clean(request.Description),
                UploadedByUserId = uploadedByUserId,
                UploadedAt = DateTime.UtcNow
            };
            _db.PatientFiles.Add(entity);
            await _db.SaveChangesAsync(ct);

            return PatientFileResponse.FromEntity(entity, uploaderName);
        }
        catch
        {
            // the row was not saved, so do not leave the file behind
            if (createdFile && File.Exists(destination))
                File.Delete(destination);
            throw;
        }
    }

    // Only an admin, or the person who uploaded the file, can delete it.
    public async Task<FileDeleteResult> DeleteAsync(
        int fileId,
        int? currentUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        var record = await _db.PatientFiles.FirstOrDefaultAsync(f => f.PatientFileId == fileId, ct);
        if (record is null) return FileDeleteResult.NotFound;

        if (!CanDelete(record, currentUserId, isAdmin)) return FileDeleteResult.Forbidden;

        _db.PatientFiles.Remove(record);
        await _db.SaveChangesAsync(ct);
        DeleteStoredFile(record.StoredFileName);
        return FileDeleteResult.Deleted;
    }

    public static bool CanDelete(PatientFile file, int? currentUserId, bool isAdmin) =>
        isAdmin || (currentUserId is not null && file.UploadedByUserId == currentUserId);

    // ---------- used when a whole patient is deleted ----------

    // The names of the files on disk that belong to the patient (call BEFORE the patient row is removed).
    public async Task<List<string>> GetStoredFileNamesAsync(int patientId, CancellationToken ct = default)
    {
        return await _db.PatientFiles
            .AsNoTracking()
            .Where(f => f.PatientId == patientId)
            .Select(f => f.StoredFileName)
            .ToListAsync(ct);
    }

    // Removes files from disk (call AFTER the database rows are gone).
    public void DeleteStoredFiles(IEnumerable<string> storedFileNames)
    {
        foreach (var storedFileName in storedFileNames)
            DeleteStoredFile(storedFileName);
    }

    // ---------- helpers ----------

    private void DeleteStoredFile(string storedFileName)
    {
        var path = ResolvePath(storedFileName);
        if (path is null) return;

        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Unable to remove stored patient file {StoredFileName}", storedFileName);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unable to remove stored patient file {StoredFileName}", storedFileName);
        }
    }

    // Turns a stored name into a full path, only if it really looks like one of OUR files (<guid>.<ext>)
    // and stays inside the storage folder (blocks path tricks such as "..\..\x").
    private string? ResolvePath(string storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName) ||
            storedFileName.Contains('/') || storedFileName.Contains('\\') || storedFileName.Contains(':'))
            return null;

        var extension = Path.GetExtension(storedFileName).ToLowerInvariant();
        if (!AllowedTypes.ContainsKey(extension) ||
            !Guid.TryParseExact(Path.GetFileNameWithoutExtension(storedFileName), "N", out _))
            return null;

        var root = Path.GetFullPath(_storageDirectory) + Path.DirectorySeparatorChar;
        var target = Path.GetFullPath(Path.Combine(_storageDirectory, storedFileName));
        return target.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? target : null;
    }

    private static string CleanFileName(string? name)
    {
        // some browsers send a full path: keep only the last part
        var normalized = (name ?? string.Empty).Replace('\\', '/');
        var fileName = normalized[(normalized.LastIndexOf('/') + 1)..].Trim();
        return new string(fileName.Where(c => !char.IsControl(c)).ToArray());
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static bool HasValidSignature(string extension, byte[] header, int bytesRead) =>
        extension switch
        {
            ".pdf" =>
                bytesRead >= 5 && header.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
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

    private static FileValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });
}
