// OWNER: P5 - (Phase 2) Business logic for public contact form and admin inbox management

using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Data;
using DentalClinic.Web.DTOs;
using DentalClinic.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Services;

public sealed class ContactValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ContactValidationException(string message, IReadOnlyDictionary<string, string[]> errors)
        : base(message)
    {
        Errors = errors;
    }
}

public sealed class ContactService
{
    private static readonly EmailAddressAttribute EmailValidator = new();
    private readonly ApplicationDbContext _db;

    public ContactService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<ContactMessageResponse> CreateAsync(
        ContactRequest request,
        CancellationToken ct = default)
    {
        var fullName = request.FullName?.Trim() ?? string.Empty;
        var email = request.Email?.Trim() ?? string.Empty;
        var phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        var subject = string.IsNullOrWhiteSpace(request.Subject) ? null : request.Subject.Trim();
        var message = request.Message?.Trim() ?? string.Empty;

        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(fullName))
        {
            errors["fullName"] = ["Full name is required."];
        }
        else if (fullName.Length > 100)
        {
            errors["fullName"] = ["Full name cannot exceed 100 characters."];
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            errors["email"] = ["Email is required."];
        }
        else if (email.Length > 100)
        {
            errors["email"] = ["Email cannot exceed 100 characters."];
        }
        else if (!EmailValidator.IsValid(email))
        {
            errors["email"] = ["Invalid email format."];
        }

        if (phone is not null && !ValidEgyptianPhoneAttribute.IsValid(phone))
        {
            errors["phone"] = [ValidEgyptianPhoneAttribute.ErrorMessageText];
        }

        if (subject is not null && subject.Length > 150)
        {
            errors["subject"] = ["Subject cannot exceed 150 characters."];
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            errors["message"] = ["Message is required."];
        }
        else if (message.Length < 10)
        {
            errors["message"] = ["Message must be at least 10 characters."];
        }
        else if (message.Length > 2000)
        {
            errors["message"] = ["Message cannot exceed 2000 characters."];
        }

        if (errors.Count > 0)
        {
            throw new ContactValidationException("Please correct the submitted fields.", errors);
        }

        var entity = new ContactMessage
        {
            FullName = fullName,
            Email = email,
            Phone = phone,
            Subject = subject,
            Message = message,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.ContactMessages.Add(entity);
        await _db.SaveChangesAsync(ct);

        return ContactMessageResponse.FromEntity(entity);
    }

    public async Task<PagedResult<ContactMessageResponse>> GetPagedAsync(
        int page = 1,
        int pageSize = 10,
        bool? isRead = null,
        string? search = null,
        CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = _db.ContactMessages.AsNoTracking().AsQueryable();

        if (isRead.HasValue)
        {
            query = query.Where(m => m.IsRead == isRead.Value);
        }

        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            var lowerTerm = term.ToLower();
            query = query.Where(m =>
                m.FullName.ToLower().Contains(lowerTerm) ||
                m.Email.ToLower().Contains(lowerTerm) ||
                (m.Subject != null && m.Subject.ToLower().Contains(lowerTerm)) ||
                m.Message.ToLower().Contains(lowerTerm));
        }

        var totalCount = await query.CountAsync(ct);
        var offset = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);

        var messages = await query
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.ContactMessageId)
            .Skip(offset)
            .Take(pageSize)
            .ToListAsync(ct);

        var items = messages.Select(ContactMessageResponse.FromEntity).ToList();
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        return new PagedResult<ContactMessageResponse>(items, page, pageSize, totalCount, totalPages);
    }

    public async Task<ContactMessageResponse?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var entity = await _db.ContactMessages
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.ContactMessageId == id, ct);

        return entity is null ? null : ContactMessageResponse.FromEntity(entity);
    }

    public async Task<ContactMessageResponse?> SetReadStatusAsync(
        int id,
        bool isRead,
        CancellationToken ct = default)
    {
        var entity = await _db.ContactMessages
            .FirstOrDefaultAsync(m => m.ContactMessageId == id, ct);

        if (entity is null)
        {
            return null;
        }

        entity.IsRead = isRead;
        await _db.SaveChangesAsync(ct);

        return ContactMessageResponse.FromEntity(entity);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        var entity = await _db.ContactMessages
            .FirstOrDefaultAsync(m => m.ContactMessageId == id, ct);

        if (entity is null)
        {
            return false;
        }

        _db.ContactMessages.Remove(entity);
        await _db.SaveChangesAsync(ct);

        return true;
    }
}
