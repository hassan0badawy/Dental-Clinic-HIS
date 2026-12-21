# Google Calendar setup

1. Create or select a Google Cloud project.
2. Enable the Google Calendar API.
3. Create a service account and download its JSON key.
4. Share each doctor's target Google Calendar with the service account email and give it permission to create and edit events.
5. Set the doctor's `CalendarId` to the shared calendar ID.
6. Store the JSON key outside Git:
   - `dotnet user-secrets set "GoogleCalendar:CredentialsPath" "/absolute/path/service-account.json" --project src/DentalClinic.Web`
   - Or set `GoogleCalendar__CredentialsPath` in the environment.
7. Set `GoogleCalendar:Enabled=true` locally or `GoogleCalendar__Enabled=true` in the environment.

Never commit service-account keys or other credentials.
