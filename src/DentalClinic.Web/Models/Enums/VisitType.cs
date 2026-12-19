// (Phase 2) Visit Type


using System.Text.Json.Serialization;

namespace DentalClinic.Web.Models.Enums
{

    // Converts the enum to its string name when serializing and deserializing JSON.
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum VisitType
    {
        Consultation,   // Represents a general medical examination.
        Treatment,      // Represents a visit where medical treatment is performed.
        FollowUp        // Represents a follow-up visit after a previous consultation or treatment.
    }
}