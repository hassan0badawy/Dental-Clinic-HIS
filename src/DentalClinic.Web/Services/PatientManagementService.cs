// OWNER: P4 - list b pagination + get + edit + delete

using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DentalClinic.Web.Services;

public sealed class PatientManagementService
{
    private readonly ApplicationDbContext _db;
    private readonly PhotoStorageService _photoStorage;
    private readonly FileService _files;

    public PatientManagementService(ApplicationDbContext db, PhotoStorageService photoStorage, FileService files)
    {
        _db = db;
        _photoStorage = photoStorage;
        _files = files;
    }

    public async Task<PagedResult<PatientResponse>> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        CancellationToken cancellationToken = default,
        int? doctorId = null)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var query = _db.Patients.AsNoTracking().AsQueryable();
        if (doctorId is int id)
            query = query.Where(p => _db.Visits.Any(v => v.PatientId == p.PatientId && v.DoctorId == id
                    && v.Status != VisitStatus.Cancelled)
                || _db.Appointments.Any(a => a.PatientId == p.PatientId && a.DoctorId == id
                    && a.Status == AppointmentStatus.Booked));
        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            var pattern = $"%{EscapeLikePattern(term)}%";
            query = query.Where(patient =>
                EF.Functions.ILike(patient.FullName, pattern) ||
                patient.Phone.Contains(term) ||
                (patient.Email != null && EF.Functions.ILike(patient.Email, pattern)));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var offset = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var patients = await query
            .OrderBy(patient => patient.PatientId)
            .Skip(offset)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        var items = patients.Select(PatientResponse.FromPatient).ToList();
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        return new PagedResult<PatientResponse>(items, page, pageSize, totalCount, totalPages);
    }

    public async Task<PatientResponse?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var patient = await _db.Patients
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.PatientId == id, cancellationToken);
        return patient is null ? null : PatientResponse.FromPatient(patient);
    }

    public async Task<PatientResponse?> UpdateAsync(
        int id,
        UpdatePatientRequest request,
        CancellationToken cancellationToken = default)
    {
        var patient = await _db.Patients.FirstOrDefaultAsync(item => item.PatientId == id, cancellationToken);
        if (patient is null)
        {
            return null;
        }

        PatientRequestValidation.Validate(request);
        PatientRequestValidation.ValidateNormalizedFields(
            request.FullName,
            request.Phone,
            request.Gender,
            request.Address);

        var email = PatientRequestValidation.NormalizeEmail(request.Email)!;
        var phone = PatientRequestValidation.NormalizePhone(request.Phone);

        if (await _db.Patients.AnyAsync(
                item => item.PatientId != id && item.Email.ToLower() == email,
                cancellationToken))
        {
            throw new PatientEmailConflictException();
        }

        if (await _db.Patients.AnyAsync(
                item => item.PatientId != id && item.Phone == phone,
                cancellationToken))
        {
            throw new PatientPhoneConflictException();
        }

        var oldPhotoPath = patient.PhotoPath;
        string? newPhotoPath = null;
        try
        {
            newPhotoPath = await _photoStorage.SaveAsync(request.Photo, cancellationToken);
            patient.FullName = request.FullName.Trim();
            patient.DateOfBirth = request.DateOfBirth;
            patient.Phone = phone;
            patient.Email = email;
            patient.Gender = PatientRequestValidation.NormalizeOptional(request.Gender);
            patient.Address = PatientRequestValidation.NormalizeOptional(request.Address);
            if (newPhotoPath is not null)
            {
                patient.PhotoPath = newPhotoPath;
            }
            else if (request.RemovePhoto)
            {
                patient.PhotoPath = null;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            _photoStorage.Delete(newPhotoPath);
            throw await ResolveUniqueConflictAsync(id, email, phone, exception, cancellationToken);
        }
        catch
        {
            _photoStorage.Delete(newPhotoPath);
            throw;
        }

        if ((newPhotoPath is not null && !string.Equals(oldPhotoPath, newPhotoPath, StringComparison.Ordinal)) ||
            (newPhotoPath is null && request.RemovePhoto && oldPhotoPath is not null))
        {
            _photoStorage.Delete(oldPhotoPath);
        }

        return PatientResponse.FromPatient(patient);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var patient = await _db.Patients.FirstOrDefaultAsync(item => item.PatientId == id, cancellationToken);
        if (patient is null)
        {
            return false;
        }

        var oldPhotoPath = patient.PhotoPath;
        // Capture names before the database cascades deletion of the file rows.
        var storedFileNames = await _files.GetStoredFileNamesAsync(id, cancellationToken);
        _db.Patients.Remove(patient);
        await _db.SaveChangesAsync(cancellationToken);
        _photoStorage.Delete(oldPhotoPath);
        _files.DeleteStoredFiles(storedFileNames);
        return true;
    }

    private static string EscapeLikePattern(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private async Task<Exception> ResolveUniqueConflictAsync(
        int id,
        string email,
        string phone,
        DbUpdateException exception,
        CancellationToken cancellationToken)
    {
        if (exception.InnerException is PostgresException pg &&
            !string.IsNullOrEmpty(pg.ConstraintName))
        {
            if (pg.ConstraintName.Contains("Phone", StringComparison.OrdinalIgnoreCase))
                return new PatientPhoneConflictException();
            if (pg.ConstraintName.Contains("Email", StringComparison.OrdinalIgnoreCase))
                return new PatientEmailConflictException();
        }

        if (await _db.Patients.AsNoTracking().AnyAsync(p => p.PatientId != id && p.Phone == phone, cancellationToken))
            return new PatientPhoneConflictException();

        return new PatientEmailConflictException();
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
        || (exception.InnerException?.GetType().Name == "SqliteException"
            && exception.InnerException.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase));
}
