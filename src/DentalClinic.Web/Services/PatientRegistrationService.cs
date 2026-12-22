// OWNER: P3 - validation + PatientCode + save el patient

using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DentalClinic.Web.Services;

public sealed class PatientRegistrationService
{
    private readonly ApplicationDbContext _db;
    private readonly PhotoStorageService _photoStorage;

    public PatientRegistrationService(ApplicationDbContext db, PhotoStorageService photoStorage)
    {
        _db = db;
        _photoStorage = photoStorage;
    }

    public async Task<Patient> RegisterAsync(
        CreatePatientRequest request,
        CancellationToken cancellationToken = default)
    {
        PatientRequestValidation.Validate(request);
        PatientRequestValidation.ValidateNormalizedFields(
            request.FullName,
            request.Phone,
            request.Gender,
            request.Address);

        var email = PatientRequestValidation.NormalizeEmail(request.Email)!;
        var phone = PatientRequestValidation.NormalizePhone(request.Phone);

        if (await _db.Patients.AnyAsync(
                patient => patient.Email.ToLower() == email,
                cancellationToken))
        {
            throw new PatientEmailConflictException();
        }

        if (await _db.Patients.AnyAsync(
                patient => patient.Phone == phone,
                cancellationToken))
        {
            throw new PatientPhoneConflictException();
        }

        string? photoPath = null;
        try
        {
            photoPath = await _photoStorage.SaveAsync(request.Photo, cancellationToken);
            var patient = new Patient
            {
                FullName = request.FullName.Trim(),
                DateOfBirth = request.DateOfBirth,
                Phone = phone,
                Email = email,
                Gender = PatientRequestValidation.NormalizeOptional(request.Gender),
                Address = PatientRequestValidation.NormalizeOptional(request.Address),
                PhotoPath = photoPath
            };

            _db.Patients.Add(patient);
            await _db.SaveChangesAsync(cancellationToken);
            return patient;
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            _photoStorage.Delete(photoPath);
            throw await ResolveUniqueConflictAsync(email, phone, exception, cancellationToken);
        }
        catch
        {
            _photoStorage.Delete(photoPath);
            throw;
        }
    }

    private async Task<Exception> ResolveUniqueConflictAsync(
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

        if (await _db.Patients.AsNoTracking().AnyAsync(p => p.Phone == phone, cancellationToken))
            return new PatientPhoneConflictException();

        if (await _db.Patients.AsNoTracking().AnyAsync(p => p.Email.ToLower() == email, cancellationToken))
            return new PatientEmailConflictException();

        return new PatientEmailConflictException();
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
        || (exception.InnerException?.GetType().Name == "SqliteException"
            && exception.InnerException.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase));
}
