using System.Text.Json.Serialization;

namespace DentalClinic.Web.Models.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CalendarSyncStatus
{
    NotSynced,
    Synced,
    Failed
}
