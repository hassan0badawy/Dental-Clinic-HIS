using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.DTOs;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class ValidEgyptianPhoneAttribute : ValidationAttribute
{
    public const string ErrorMessageText =
        "Enter a valid Egyptian mobile number (11 digits starting with 010, 011, 012, or 015, optionally prefixed with +20 or 0020).";

    public static string Normalize(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return string.Empty;
        }

        var digits = new string(phone.Where(character => character is >= '0' and <= '9').ToArray());
        if (digits.StartsWith("0020", StringComparison.Ordinal))
        {
            return $"0{digits[4..]}";
        }

        if (digits.StartsWith("20", StringComparison.Ordinal))
        {
            return $"0{digits[2..]}";
        }

        return digits;
    }

    public static bool IsValid(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return false;
        }

        var trimmed = phone.Trim();
        if (trimmed.Length > 20)
        {
            return false;
        }

        if (!trimmed.All(character => character is >= '0' and <= '9' || "+-() ".Contains(character)))
        {
            return false;
        }

        if (trimmed.LastIndexOf('+') > 0)
        {
            return false;
        }

        var normalized = Normalize(trimmed);
        return normalized.Length == 11
            && normalized[0] == '0'
            && normalized[1] == '1'
            && normalized[2] is '0' or '1' or '2' or '5';
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null || (value is string text && string.IsNullOrWhiteSpace(text)))
        {
            return ValidationResult.Success;
        }

        if (value is string raw && IsValid(raw))
        {
            return ValidationResult.Success;
        }

        var memberNames = string.IsNullOrWhiteSpace(validationContext.MemberName)
            ? null
            : new[] { validationContext.MemberName };
        return new ValidationResult(ErrorMessage ?? ErrorMessageText, memberNames);
    }
}
