namespace DentalClinic.Web.Services.Calendar;

public sealed class CalendarResult
{
    public bool Success { get; init; }
    public string? EventId { get; init; }
    public string? Error { get; init; }

    public static CalendarResult Ok(string? eventId = null) => new() { Success = true, EventId = eventId };
    public static CalendarResult Fail(string error) => new() { Success = false, Error = error };
}

public interface ICalendarService
{
    Task<CalendarResult> CreateEventAsync(string calendarId, string title, DateTime startUtc, DateTime endUtc, CancellationToken ct = default);
    Task<CalendarResult> UpdateEventAsync(string calendarId, string eventId, string title, DateTime startUtc, DateTime endUtc, CancellationToken ct = default);
    Task<CalendarResult> DeleteEventAsync(string calendarId, string eventId, CancellationToken ct = default);
}
