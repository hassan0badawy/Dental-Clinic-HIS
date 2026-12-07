using System.ComponentModel.DataAnnotations;

namespace DentalClinic.Web.DTOs;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class ValidPatientDateOfBirthAttribute : ValidationAttribute
{
    private static readonly DateOnly EarliestDate = new(1900, 1, 1);

    public ValidPatientDateOfBirthAttribute()
    {
        ErrorMessage = "Date of birth must be between 1900-01-01 and today.";
    }

    public override bool IsValid(object? value)
    {
        if (value is not DateOnly date)
        {
            return false;
        }

        return date >= EarliestDate && date <= DateOnly.FromDateTime(DateTime.Today);
    }
}
