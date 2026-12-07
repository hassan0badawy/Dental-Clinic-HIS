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

        var email = PatientRequestValidation.NormalizeEmail(request.Email);
        if (email is not null && await _db.Patients.AnyAsync(
                patient => patient.Email != null && patient.Email.ToLower() == email,
                cancellationToken))
        {
            throw new PatientEmailConflictException();
        }

        string? photoPath = null;
        try
        {
            photoPath = await _photoStorage.SaveAsync(request.Photo, cancellationToken);
            var patient = new Patient
            {
                FullName = request.FullName.Trim(),
                DateOfBirth = request.DateOfBirth,
                Phone = request.Phone.Trim(),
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
            throw new PatientEmailConflictException();
        }
        catch
        {
            _photoStorage.Delete(photoPath);
            throw;
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
}
