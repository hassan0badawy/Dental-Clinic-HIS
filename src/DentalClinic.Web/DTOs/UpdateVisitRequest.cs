// OWNER: P3 - (Phase 2) Update Visit Request

using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.DTOs;

public class UpdateVisitRequest
{
	// The ID of the doctor responsible for the visit.
	[Range(1, int.MaxValue, ErrorMessage = "Please choose a doctor.")]
	public int DoctorId { get; set; }

	// Specifies the type of visit.
	public VisitType VisitType { get; set; }

	// The visit date and time. If null, the current UTC time can be used.
	public DateTime? VisitDate { get; set; }

	// The medical diagnosis, with a maximum length of 500 characters.
	[StringLength(500)]
	public string? Diagnosis { get; set; }

	// The doctor's clinical notes, with a maximum length of 2000 characters.
	[StringLength(2000)]
	public string? ClinicalNotes { get; set; }

	// The follow-up date, if required.
	public DateOnly? FollowUpDate { get; set; }

	// Additional notes related to the follow-up.
	[StringLength(500)]
	public string? FollowUpNotes { get; set; }

	// The complete list of procedures that replaces the existing procedures during an update.
	public List<ProcedureRequest> Procedures { get; set; } = new();
}