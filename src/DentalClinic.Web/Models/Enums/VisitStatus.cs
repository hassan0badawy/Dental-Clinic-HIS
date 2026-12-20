// (Phase 2) Visit Status

using System.Text.Json.Serialization;

namespace DentalClinic.Web.Models.Enums
{
	// Converts enum values to their string names instead of numbers in JSON.
	[JsonConverter(typeof(JsonStringEnumConverter))]
	public enum VisitStatus
	{
		InProgress,   // The visit is in progress and can be edited.
		Completed,    // The visit is completed and locked from further editing.
		Cancelled     // The visit is cancelled and locked from further editing.
	}
}