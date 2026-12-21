using System.Collections.Concurrent;

namespace DentalClinic.Web.Services.Calendar;

public sealed class FakeCalendarService : ICalendarService
{
    private readonly ConcurrentDictionary<string, byte> _events = new();
    private bool _fail;

    public void SetFailureMode(bool fail) => _fail = fail;

    public Task<CalendarResult> CreateEventAsync(string calendarId, string title, DateTime startUtc, DateTime endUtc, CancellationToken ct = default)
    {
        if (_fail) return Task.FromResult(CalendarResult.Fail("Calendar service unavailable."));
        var eventId = $"fake-{Guid.NewGuid():N}";
        _events.TryAdd(eventId, 0);
        return Task.FromResult(CalendarResult.Ok(eventId));
    }

    public Task<CalendarResult> UpdateEventAsync(string calendarId, string eventId, string title, DateTime startUtc, DateTime endUtc, CancellationToken ct = default)
    {
        if (_fail) return Task.FromResult(CalendarResult.Fail("Calendar service unavailable."));
        _events.TryAdd(eventId, 0);
        return Task.FromResult(CalendarResult.Ok(eventId));
    }

    public Task<CalendarResult> DeleteEventAsync(string calendarId, string eventId, CancellationToken ct = default)
    {
        if (_fail) return Task.FromResult(CalendarResult.Fail("Calendar service unavailable."));
        _events.TryRemove(eventId, out _);
        return Task.FromResult(CalendarResult.Ok());
    }
}
