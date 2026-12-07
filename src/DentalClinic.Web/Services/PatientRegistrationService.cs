// OWNER: P3 - validation + save el patient

using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DentalClinic.Web.Services;

public sealed record PatientRegistrationResult(
    bool Success,
    Patient? Patient = null,
    string? ErrorMessage = null,
    int StatusCode = StatusCodes.Status201Created);

public class PatientRegistrationService
{
    private readonly ApplicationDbContext _db;
    private readonly PhotoStorageService _photoStorage;

    public PatientRegistrationService(
        ApplicationDbContext db,
        PhotoStorageService photoStorage)
    {
        _db = db;
        _photoStorage = photoStorage;
    }

    public async Task<PatientRegistrationResult> RegisterAsync(
        CreatePatientRequest request,
        CancellationToken cancellationToken = default)
    {
        var fullName = request.FullName?.Trim() ?? string.Empty;
        if (fullName.Length < 2 || fullName.Length > 100)
        {
            return new PatientRegistrationResult(
                false,
                ErrorMessage: "Full name must be between 2 and 100 characters.",
                StatusCode: StatusCodes.Status400BadRequest);
        }

        if (request.DateOfBirth is null)
        {
            return new PatientRegistrationResult(
                false,
                ErrorMessage: "Date of birth is required.",
                StatusCode: StatusCodes.Status400BadRequest);
        }

        var dob = request.DateOfBirth.Value;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (dob > today)
        {
            return new PatientRegistrationResult(
                false,
                ErrorMessage: "Date of birth cannot be in the future.",
                StatusCode: StatusCodes.Status400BadRequest);
        }

        if (dob < new DateOnly(1900, 1, 1))
        {
            return new PatientRegistrationResult(
                false,
                ErrorMessage: "Please enter a valid date of birth.",
                StatusCode: StatusCodes.Status400BadRequest);
        }

        var phone = request.Phone?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(phone) || phone.Length > 20)
        {
            return new PatientRegistrationResult(
                false,
                ErrorMessage: "Phone number is required and cannot exceed 20 characters.",
                StatusCode: StatusCodes.Status400BadRequest);
        }

        var gender = string.IsNullOrWhiteSpace(request.Gender) ? null : request.Gender.Trim();
        if (gender is not null && gender.Length > 10)
        {
            return new PatientRegistrationResult(
                false,
                ErrorMessage: "Gender cannot exceed 10 characters.",
                StatusCode: StatusCodes.Status400BadRequest);
        }

        var normalizedEmail = string.IsNullOrWhiteSpace(request.Email)
            ? null
            : request.Email.Trim().ToLowerInvariant();

        if (normalizedEmail is not null)
        {
            var emailExists = await _db.Patients.AnyAsync(
                p => p.Email != null && p.Email.ToLower() == normalizedEmail,
                cancellationToken);

            if (emailExists)
            {
                return new PatientRegistrationResult(
                    false,
                    ErrorMessage: "A patient with this email address already exists.",
                    StatusCode: StatusCodes.Status409Conflict);
            }
        }

        var address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();

        string? photoPath = null;
        if (request.Photo is not null)
        {
            try
            {
                photoPath = await _photoStorage.SavePhotoAsync(request.Photo, cancellationToken);
            }
            catch (ArgumentException ex)
            {
                return new PatientRegistrationResult(
                    false,
                    ErrorMessage: ex.Message,
                    StatusCode: StatusCodes.Status400BadRequest);
            }
        }

        var patient = new Patient
        {
            FullName = fullName,
            DateOfBirth = dob,
            Gender = gender,
            Phone = phone,
            Email = normalizedEmail,
            Address = address,
            PhotoPath = photoPath
        };

        try
        {
            _db.Patients.Add(patient);
            await _db.SaveChangesAsync(cancellationToken);

            return new PatientRegistrationResult(
                true,
                Patient: patient,
                StatusCode: StatusCodes.Status201Created);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            _photoStorage.DeletePhoto(photoPath);

            return new PatientRegistrationResult(
                false,
                ErrorMessage: "A patient with this email address already exists.",
                StatusCode: StatusCodes.Status409Conflict);
        }
        catch
        {
            _photoStorage.DeletePhoto(photoPath);
            throw;
        }
    }
}
