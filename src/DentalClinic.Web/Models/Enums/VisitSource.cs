using System.Text.Json.Serialization;

namespace DentalClinic.Web.Models.Enums;

// How the patient arrived. Independent from VisitType (the medical service).
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum VisitSource
{
    Scheduled,   // started from an appointment (AppointmentId is required)
    WalkIn       // no booking (AppointmentId is null)
}
