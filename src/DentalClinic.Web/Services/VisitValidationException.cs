// (Phase 2) Visit errors (same idea as PatientServiceExceptions).
// The service throws them and the controller turns them into HTTP status codes.

namespace DentalClinic.Web.Services;

// Invalid data -> the controller returns 400
public sealed class VisitValidationException : Exception
{
    public VisitValidationException(
        IReadOnlyDictionary<string, string[]> errors,
        string message = "Please correct the highlighted fields.")
        : base(message)
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

// The visit is locked (Completed / Cancelled) -> the controller returns 409
public sealed class VisitLockedException : Exception
{
    public VisitLockedException(string message) : base(message) { }
}