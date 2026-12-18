// (Phase 2) Procedure DTOs: Incoming and outgoing data.

using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Models;

namespace DentalClinic.Web.DTOs;

// Defines the data received from the frontend when creating a procedure.
public class ProcedureRequest
{
	// The procedure name is required.
	// The name must contain between 2 and 100 characters.
	[Required]
	[StringLength(100, MinimumLength = 2)]
	public string Name { get; set; } = string.Empty;

	// The tooth number must be within the specified range, if provided.
	[Range(1, 85)]
	public int? ToothNumber { get; set; }

	// Optional notes with a maximum length of 500 characters.
	[StringLength(500)]
	public string? Notes { get; set; }
}

// Defines the data returned from the backend to the frontend.
public sealed class ProcedureResponse
{
	public int ProcedureId { get; init; }
	public int VisitId { get; init; }
	public string Name { get; init; } = string.Empty;
	public int? ToothNumber { get; init; }
	public string? Notes { get; init; }
	public DateTime PerformedAt { get; init; }

	// Creates a response DTO by mapping data from a Procedure entity.
	public static ProcedureResponse FromProcedure(Procedure p) => new()
	{
		ProcedureId = p.ProcedureId,
		VisitId = p.VisitId,
		Name = p.Name,
		ToothNumber = p.ToothNumber,
		Notes = p.Notes,
		PerformedAt = p.PerformedAt
	};
}