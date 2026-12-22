// OWNER: P1 - Doctor profile & account management service

using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DentalClinic.Web.Services;

/// <summary>
/// Manages clinic Doctor profiles and transactional Doctor user/profile creation.
/// </summary>
public class DoctorService
{
    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;

    public DoctorService(ApplicationDbContext db, IPasswordHasher<User> passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    public async Task<IReadOnlyList<DoctorResponse>> GetAllDoctorsAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Doctors
            .AsNoTracking()
            .Include(d => d.User)
            .Where(d => d.User.Role == Role.Doctor);

        if (!includeInactive)
        {
            query = query.Where(d => d.User.IsActive);
        }

        var doctors = await query
            .OrderBy(d => d.DoctorId)
            .ToListAsync(cancellationToken);

        return doctors.Select(DoctorResponse.FromEntity).ToList();
    }

    public async Task<DoctorResponse?> GetDoctorByIdAsync(
        int doctorId,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Doctors
            .AsNoTracking()
            .Include(d => d.User)
            .Where(d => d.DoctorId == doctorId && d.User.Role == Role.Doctor);

        if (!includeInactive)
        {
            query = query.Where(d => d.User.IsActive);
        }

        var doctor = await query.FirstOrDefaultAsync(cancellationToken);
        return doctor is null ? null : DoctorResponse.FromEntity(doctor);
    }

    public async Task<IReadOnlyList<AdminDoctorResponse>> GetAllDoctorsForAdminAsync(
        CancellationToken cancellationToken = default)
    {
        var doctors = await _db.Doctors
            .AsNoTracking()
            .Include(d => d.User)
            .Where(d => d.User.Role == Role.Doctor)
            .OrderBy(d => d.DoctorId)
            .ToListAsync(cancellationToken);

        return doctors.Select(AdminDoctorResponse.FromEntity).ToList();
    }

    public async Task<AdminDoctorResponse?> GetDoctorByIdForAdminAsync(
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _db.Doctors
            .AsNoTracking()
            .Include(d => d.User)
            .FirstOrDefaultAsync(
                d => d.DoctorId == doctorId && d.User.Role == Role.Doctor,
                cancellationToken);

        return doctor is null ? null : AdminDoctorResponse.FromEntity(doctor);
    }

    public async Task<AdminDoctorResponse> CreateDoctorAsync(
        CreateDoctorRequest request,
        CancellationToken cancellationToken = default)
    {
        var fullName = NormalizeRequiredText(request.FullName, "fullName", "Full name is required.");
        var email = NormalizeEmail(request.Email);
        var specialty = NormalizeRequiredText(request.Specialty, "specialty", "Specialty is required.");
        var phone = NormalizeOptionalText(request.Phone);
        if (phone is not null && !ValidEgyptianPhoneAttribute.IsValid(phone))
        {
            throw new DoctorValidationException(
                "Please correct the submitted fields.",
                new Dictionary<string, string[]> { ["phone"] = [ValidEgyptianPhoneAttribute.ErrorMessageText] });
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
        {
            throw new DoctorValidationException(
                "Please correct the submitted fields.",
                new Dictionary<string, string[]> { ["password"] = ["Password must be at least 8 characters."] });
        }

        var emailExists = await _db.Users
            .AnyAsync(u => u.Email.ToLower() == email, cancellationToken);
        if (emailExists)
        {
            throw new DoctorConflictException("email", "A user with this email already exists.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var user = new User
            {
                FullName = fullName,
                Email = email,
                Phone = phone,
                Address = NormalizeOptionalText(request.Address),
                Role = Role.Doctor,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

            _db.Users.Add(user);
            await _db.SaveChangesAsync(cancellationToken);

            var doctor = await EnsureDoctorProfileForUserAsync(
                user.UserId,
                specialty,
                request.Bio,
                request.CalendarId,
                cancellationToken);
            doctor.User = user;

            await transaction.CommitAsync(cancellationToken);
            return AdminDoctorResponse.FromEntity(doctor);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception, out var constraintName))
        {
            throw MapUniqueConstraintConflict(constraintName);
        }
    }

    public async Task<AdminDoctorResponse?> UpdateDoctorByAdminAsync(
        int doctorId,
        UpdateDoctorByAdminRequest request,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _db.Doctors
            .Include(d => d.User)
            .FirstOrDefaultAsync(
                d => d.DoctorId == doctorId && d.User.Role == Role.Doctor,
                cancellationToken);
        if (doctor is null)
        {
            return null;
        }

        var fullName = NormalizeRequiredText(request.FullName, "fullName", "Full name is required.");
        var email = NormalizeEmail(request.Email);
        var specialty = NormalizeRequiredText(request.Specialty, "specialty", "Specialty is required.");
        var phone = NormalizeOptionalText(request.Phone);
        if (phone is not null && !ValidEgyptianPhoneAttribute.IsValid(phone))
        {
            throw new DoctorValidationException(
                "Please correct the submitted fields.",
                new Dictionary<string, string[]> { ["phone"] = [ValidEgyptianPhoneAttribute.ErrorMessageText] });
        }

        var emailInUse = await _db.Users
            .AnyAsync(u => u.UserId != doctor.UserId && u.Email.ToLower() == email, cancellationToken);
        if (emailInUse)
        {
            throw new DoctorConflictException("email", "A user with this email already exists.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            doctor.User.FullName = fullName;
            doctor.User.Email = email;
            doctor.User.Phone = phone;
            doctor.User.Address = NormalizeOptionalText(request.Address);
            if (request.IsActive.HasValue)
            {
                doctor.User.IsActive = request.IsActive.Value;
            }

            doctor.Specialty = specialty;
            doctor.Bio = NormalizeOptionalText(request.Bio);
            doctor.CalendarId = NormalizeOptionalText(request.CalendarId);

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return AdminDoctorResponse.FromEntity(doctor);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception, out var constraintName))
        {
            throw MapUniqueConstraintConflict(constraintName);
        }
    }

    public async Task<DoctorResponse?> GetMyProfileAsync(
        int authenticatedUserId,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _db.Doctors
            .AsNoTracking()
            .Include(d => d.User)
            .FirstOrDefaultAsync(
                d => d.UserId == authenticatedUserId && d.User.Role == Role.Doctor && d.User.IsActive,
                cancellationToken);

        return doctor is null ? null : DoctorResponse.FromEntity(doctor);
    }

    public async Task<DoctorResponse?> UpdateMyProfileAsync(
        int authenticatedUserId,
        UpdateDoctorSelfProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _db.Doctors
            .Include(d => d.User)
            .FirstOrDefaultAsync(
                d => d.UserId == authenticatedUserId && d.User.Role == Role.Doctor && d.User.IsActive,
                cancellationToken);
        if (doctor is null)
        {
            return null;
        }

        doctor.Specialty = NormalizeRequiredText(request.Specialty, "specialty", "Specialty is required.");
        doctor.Bio = NormalizeOptionalText(request.Bio);

        await _db.SaveChangesAsync(cancellationToken);
        return DoctorResponse.FromEntity(doctor);
    }

    /// <summary>
    /// Shared helper that ensures a Doctor profile exists for the given UserId,
    /// participating in the caller's active database transaction without starting or committing its own.
    /// </summary>
    public async Task<Doctor> EnsureDoctorProfileForUserAsync(
        int userId,
        string specialty,
        string? bio,
        string? calendarId,
        CancellationToken cancellationToken = default)
    {
        var existing = await _db.Doctors
            .FirstOrDefaultAsync(d => d.UserId == userId, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var normalizedSpecialty = NormalizeRequiredText(specialty, "specialty", "Specialty is required.");

        var doctor = new Doctor
        {
            UserId = userId,
            Specialty = normalizedSpecialty,
            Bio = NormalizeOptionalText(bio),
            CalendarId = NormalizeOptionalText(calendarId)
        };

        _db.Doctors.Add(doctor);
        await _db.SaveChangesAsync(cancellationToken);
        return doctor;
    }

    public static bool IsUniqueViolation(DbUpdateException exception, out string? constraintName)
    {
        if (exception.InnerException is PostgresException pgException &&
            pgException.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            constraintName = pgException.ConstraintName;
            return true;
        }

        constraintName = null;
        return false;
    }

    private static DoctorConflictException MapUniqueConstraintConflict(string? constraintName)
    {
        if (string.Equals(constraintName, "IX_Doctor_UserID", StringComparison.OrdinalIgnoreCase))
        {
            return new DoctorConflictException("userId", "A doctor profile already exists for this user.");
        }

        return new DoctorConflictException("email", "A user with this email already exists.");
    }

    private static string NormalizeRequiredText(string? value, string field, string errorMessage)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new DoctorValidationException(
                "Please correct the submitted fields.",
                new Dictionary<string, string[]> { [field] = [errorMessage] });
        }

        return trimmed;
    }

    private static string NormalizeEmail(string? email)
    {
        var normalized = email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new DoctorValidationException(
                "Please correct the submitted fields.",
                new Dictionary<string, string[]> { ["email"] = ["Email is required."] });
        }

        return normalized;
    }

    private static string? NormalizeOptionalText(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }
}

public sealed class DoctorValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public DoctorValidationException(string message, IReadOnlyDictionary<string, string[]> errors)
        : base(message)
    {
        Errors = errors;
    }
}

public sealed class DoctorConflictException : Exception
{
    public string Field { get; }

    public DoctorConflictException(string field, string message)
        : base(message)
    {
        Field = field;
    }
}
