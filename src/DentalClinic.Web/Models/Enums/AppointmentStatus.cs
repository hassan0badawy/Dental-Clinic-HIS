using System.Text.Json.Serialization;

namespace DentalClinic.Web.Models.Enums
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum AppointmentStatus
    {
        Booked,
        Completed,
        Cancelled,
        NoShow
    }
}