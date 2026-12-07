namespace DentalClinic.Web.Services;

public sealed class PatientValidationException : Exception
{
    public PatientValidationException(
        IReadOnlyDictionary<string, string[]> errors,
        string message = "Please correct the highlighted fields.")
        : base(message)
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

public sealed class PatientEmailConflictException : Exception
{
    public PatientEmailConflictException()
        : base("A patient with this email address already exists.")
    {
    }
}
