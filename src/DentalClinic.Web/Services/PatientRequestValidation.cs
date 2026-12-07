using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.Services;

internal static class PatientRequestValidation
{
    public static void Validate(object request)
    {
        var validationResults = new List<ValidationResult>();
        var context = new ValidationContext(request);
        if (Validator.TryValidateObject(request, context, validationResults, validateAllProperties: true))
        {
            return;
        }

        var errors = validationResults
            .SelectMany(result =>
            {
                var members = result.MemberNames.DefaultIfEmpty("request");
                return members.Select(member => new
                {
                    Member = member,
                    Message = result.ErrorMessage ?? "The value is invalid."
                });
            })
            .GroupBy(item => item.Member)
            .ToDictionary(
                group => group.Key,
                group => group.Select(item => item.Message).Distinct().ToArray());

        throw new PatientValidationException(errors);
    }

    public static string? NormalizeOptional(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }

    public static string? NormalizeEmail(string? value) =>
        NormalizeOptional(value)?.ToLowerInvariant();

    public static void ValidateNormalizedFields(
        string fullName,
        string phone,
        string? gender,
        string? address)
    {
        var errors = new Dictionary<string, string[]>();
        var normalizedName = fullName.Trim();
        if (normalizedName.Length is < 2 or > 100)
        {
            errors["FullName"] = ["Full name must be between 2 and 100 characters."];
        }

        if (string.IsNullOrWhiteSpace(phone) || phone.Trim().Length > 20 ||
            !phone.Trim().All(character => char.IsDigit(character) || "+-() ".Contains(character)))
        {
            errors["Phone"] = ["Enter a valid phone number (up to 20 digits and +, -, parentheses or spaces)."];
        }

        if (gender is not null && gender.Trim().Length > 10)
        {
            errors["Gender"] = ["Gender must be 10 characters or fewer."];
        }

        if (address is not null && address.Trim().Length > 255)
        {
            errors["Address"] = ["Address must be 255 characters or fewer."];
        }

        if (errors.Count > 0)
        {
            throw new PatientValidationException(errors);
        }
    }
}
