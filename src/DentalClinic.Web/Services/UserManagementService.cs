using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Services;

/// <summary>
/// Manages clinic staff accounts (Doctor and Staff roles) for Admin operations.
/// </summary>
public class UserManagementService
{
    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly DoctorService _doctorService;

    public UserManagementService(
        ApplicationDbContext db,
        IPasswordHasher<User> passwordHasher,
        DoctorService doctorService)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _doctorService = doctorService;
    }

    /// <summary>
    /// Creates a new Doctor or Staff user account with a hashed password.
    /// </summary>
    public async Task<StaffUserResponse> CreateStaffAsync(
        CreateStaffUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var role = ParseAllowedStaffRole(request.Role);
        var fullName = NormalizeRequiredText(request.FullName, "FullName", "Full name is required.");
        var email = NormalizeEmail(request.Email);
        var phone = NormalizeOptionalText(request.Phone);
        if (phone is not null && !ValidEgyptianPhoneAttribute.IsValid(phone))
        {
            throw new StaffValidationException(
                "Please correct the submitted fields.",
                new Dictionary<string, string[]> { ["phone"] = [ValidEgyptianPhoneAttribute.ErrorMessageText] });
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
        {
            throw new StaffValidationException(
                "Please correct the submitted fields.",
                new Dictionary<string, string[]> { ["password"] = ["Password must be at least 8 characters."] });
        }

        var emailExists = await _db.Users
            .AnyAsync(u => u.Email.ToLower() == email, cancellationToken);
        if (emailExists)
        {
            throw new StaffEmailConflictException("A user with this email already exists.");
        }

        var user = new User
        {
            FullName = fullName,
            Email = email,
            Phone = phone,
            Address = NormalizeOptionalText(request.Address),
            Role = role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        if (role == Role.Doctor)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                _db.Users.Add(user);
                await _db.SaveChangesAsync(cancellationToken);

                await _doctorService.EnsureDoctorProfileForUserAsync(
                    user.UserId,
                    "Not specified",
                    null,
                    null,
                    cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (DoctorService.IsUniqueViolation(exception, out var constraintName))
            {
                if (string.Equals(constraintName, "IX_Doctor_UserID", StringComparison.OrdinalIgnoreCase))
                {
                    throw new DoctorConflictException("userId", "A doctor profile already exists for this user.");
                }

                throw new StaffEmailConflictException("A user with this email already exists.");
            }
        }
        else
        {
            try
            {
                _db.Users.Add(user);
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (DoctorService.IsUniqueViolation(exception, out _))
            {
                throw new StaffEmailConflictException("A user with this email already exists.");
            }
        }

        return StaffUserResponse.FromUser(user);
    }

    /// <summary>
    /// Returns all Doctor and Staff accounts ordered by UserId.
    /// </summary>
    public async Task<IReadOnlyList<StaffUserResponse>> GetAllStaffAsync(
        CancellationToken cancellationToken = default)
    {
        return await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == Role.Doctor || u.Role == Role.Staff)
            .OrderBy(u => u.UserId)
            .Select(u => new StaffUserResponse
            {
                UserId = u.UserId,
                FullName = u.FullName,
                Email = u.Email,
                Phone = u.Phone,
                Address = u.Address,
                Role = u.Role.ToString(),
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Returns a single Doctor or Staff account by id, or null if not found.
    /// </summary>
    public async Task<StaffUserResponse?> GetStaffByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.UserId == id && (u.Role == Role.Doctor || u.Role == Role.Staff),
                cancellationToken);

        return user is null ? null : StaffUserResponse.FromUser(user);
    }

    /// <summary>
    /// Updates profile fields and role (Doctor or Staff only) for an existing staff account.
    /// </summary>
    public async Task<StaffUserResponse?> UpdateStaffAsync(
        int id,
        UpdateStaffUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(
                u => u.UserId == id && (u.Role == Role.Doctor || u.Role == Role.Staff),
                cancellationToken);
        if (user is null)
            return null;

        var role = ParseAllowedStaffRole(request.Role);
        var fullName = NormalizeRequiredText(request.FullName, "FullName", "Full name is required.");
        var email = NormalizeEmail(request.Email);
        var phone = NormalizeOptionalText(request.Phone);
        if (phone is not null && !ValidEgyptianPhoneAttribute.IsValid(phone))
        {
            throw new StaffValidationException(
                "Please correct the submitted fields.",
                new Dictionary<string, string[]> { ["phone"] = [ValidEgyptianPhoneAttribute.ErrorMessageText] });
        }

        var emailInUse = await _db.Users
            .AnyAsync(u => u.UserId != id && u.Email.ToLower() == email, cancellationToken);
        if (emailInUse)
        {
            throw new StaffEmailConflictException("A user with this email already exists.");
        }

        user.FullName = fullName;
        user.Email = email;
        user.Phone = phone;
        user.Address = NormalizeOptionalText(request.Address);
        user.Role = role;

        if (role == Role.Doctor)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
                await _doctorService.EnsureDoctorProfileForUserAsync(
                    user.UserId,
                    "Not specified",
                    null,
                    null,
                    cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (DoctorService.IsUniqueViolation(exception, out var constraintName))
            {
                if (string.Equals(constraintName, "IX_Doctor_UserID", StringComparison.OrdinalIgnoreCase))
                {
                    throw new DoctorConflictException("userId", "A doctor profile already exists for this user.");
                }

                throw new StaffEmailConflictException("A user with this email already exists.");
            }
        }
        else
        {
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (DoctorService.IsUniqueViolation(exception, out _))
            {
                throw new StaffEmailConflictException("A user with this email already exists.");
            }
        }

        return StaffUserResponse.FromUser(user);
    }

    /// <summary>
    /// Activates or deactivates an existing Doctor or Staff account.
    /// </summary>
    public async Task<StaffUserResponse?> SetStaffStatusAsync(
        int id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(
                u => u.UserId == id && (u.Role == Role.Doctor || u.Role == Role.Staff),
                cancellationToken);
        if (user is null)
            return null;

        user.IsActive = isActive;
        await _db.SaveChangesAsync(cancellationToken);

        return StaffUserResponse.FromUser(user);
    }

    private static Role ParseAllowedStaffRole(string? rawRole)
    {
        if (string.IsNullOrWhiteSpace(rawRole) ||
            !Enum.TryParse<Role>(rawRole.Trim(), ignoreCase: true, out var parsedRole) ||
            (parsedRole != Role.Doctor && parsedRole != Role.Staff))
        {
            throw new StaffValidationException(
                "Only Doctor and Staff roles are allowed.",
                new Dictionary<string, string[]>
                {
                    ["role"] = ["Role must be either 'Doctor' or 'Staff'."]
                });
        }

        return parsedRole;
    }

    private static string NormalizeRequiredText(string? value, string field, string errorMessage)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new StaffValidationException(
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
            throw new StaffValidationException(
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

public sealed class StaffValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public StaffValidationException(string message, IReadOnlyDictionary<string, string[]> errors)
        : base(message)
    {
        Errors = errors;
    }
}

public sealed class StaffEmailConflictException : Exception
{
    public StaffEmailConflictException(string message) : base(message) { }
}
