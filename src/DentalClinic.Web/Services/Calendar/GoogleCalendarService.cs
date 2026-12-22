using Google.Apis.Auth.OAuth2;
using Google.Apis.Calendar.v3;
using Google.Apis.Calendar.v3.Data;
using Google.Apis.Services;

namespace DentalClinic.Web.Services.Calendar;

public sealed class GoogleCalendarService : ICalendarService
{
    private readonly CalendarService _service;

    public GoogleCalendarService(string credentialsPath)
    {
        GoogleCredential credential;
        using (var stream = File.OpenRead(credentialsPath))
            credential = GoogleCredential.FromStream(stream).CreateScoped(CalendarService.Scope.Calendar);

        _service = new CalendarService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Dental Clinic HIS"
        });
    }

    public async Task<CalendarResult> CreateEventAsync(string calendarId, string title,
        DateTime startUtc, DateTime endUtc, CancellationToken ct = default)
    {
        try
        {
            var calendarEvent = new Event
            {
                Summary = title,
                Start = new EventDateTime { DateTimeDateTimeOffset = startUtc },
                End = new EventDateTime { DateTimeDateTimeOffset = endUtc }
            };
            var created = await _service.Events.Insert(calendarEvent, calendarId).ExecuteAsync(ct);
            return CalendarResult.Ok(created.Id);
        }
        catch (Exception)
        {
            return CalendarResult.Fail("Google Calendar event could not be created.");
        }
    }

    public async Task<CalendarResult> UpdateEventAsync(string calendarId, string eventId, string title,
        DateTime startUtc, DateTime endUtc, CancellationToken ct = default)
    {
        try
        {
            var calendarEvent = new Event
            {
                Id = eventId,
                Summary = title,
                Start = new EventDateTime { DateTimeDateTimeOffset = startUtc },
                End = new EventDateTime { DateTimeDateTimeOffset = endUtc }
            };
            var updated = await _service.Events.Update(calendarEvent, calendarId, eventId).ExecuteAsync(ct);
            return CalendarResult.Ok(updated.Id);
        }
        catch (Exception)
        {
            return CalendarResult.Fail("Google Calendar event could not be updated.");
        }
    }

    public async Task<CalendarResult> DeleteEventAsync(string calendarId, string eventId, CancellationToken ct = default)
    {
        try
        {
            await _service.Events.Delete(calendarId, eventId).ExecuteAsync(ct);
            return CalendarResult.Ok();
        }
        catch (Google.GoogleApiException ex) when (ex.HttpStatusCode is System.Net.HttpStatusCode.NotFound
                                                   or System.Net.HttpStatusCode.Gone)
        {
            return CalendarResult.Ok();   // already deleted: the goal is reached
        }
        catch (Exception)
        {
            return CalendarResult.Fail("Google Calendar event could not be deleted.");
        }
    }
}
