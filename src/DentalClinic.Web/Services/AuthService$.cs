// OWNER: P2 - check el email w el password hash

using DentalClinic.Web.Data;
using DentalClinic.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Services;

public class AuthService
{
    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;

    public AuthService(ApplicationDbContext db, IPasswordHasher<User> passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    public async Task<User?> ValidateCredentialsAsync(string email, string password)
    {
        var normalizedEmail = email.Trim().ToLower();

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

        if (user == null || !user.IsActive)
            return null;

        var verificationResult = _passwordHasher.VerifyHashedPassword(
            user,
            user.PasswordHash,
            password
        );

        if (verificationResult == PasswordVerificationResult.Failed)
            return null;

        return user;
    }

    public async Task<object?> GetProfileByIdAsync(int userId, CancellationToken cancellationToken = default)
    {
        return await _db.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId && u.IsActive)
            .Select(u => new
            {
                userId = u.UserId,
                fullName = u.FullName,
                email = u.Email,
                phone = u.Phone,
                address = u.Address,
                role = u.Role.ToString(),
                isActive = u.IsActive,
                createdAt = u.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<object?> UpdateOwnProfileAsync(
        int userId,
        string fullName,
        string? phone,
        string? address,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.UserId == userId && u.IsActive, cancellationToken);
        if (user is null)
        {
            return null;
        }

        user.FullName = fullName.Trim();
        user.Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        user.Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();

        await _db.SaveChangesAsync(cancellationToken);

        return new
        {
            userId = user.UserId,
            fullName = user.FullName,
            email = user.Email,
            phone = user.Phone,
            address = user.Address,
            role = user.Role.ToString(),
            isActive = user.IsActive,
            createdAt = user.CreatedAt
        };
    }
}