namespace DentalClinic.Web.Services;

public sealed class AppointmentValidationException : Exception
{
    public AppointmentValidationException(IReadOnlyDictionary<string, string[]> errors, string message = "Please correct the highlighted fields.")
        : base(message)
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

public sealed class AppointmentConflictException : Exception
{
    public AppointmentConflictException(string message)
        : base(message) { }
}
