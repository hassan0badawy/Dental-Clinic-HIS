// (Phase 2) Create a new visit with its procedures

using System.ComponentModel.DataAnnotations;
using DentalClinic.Web.Models.Enums;

namespace DentalClinic.Web.DTOs;

public class CreateVisitRequest : UpdateVisitRequest
{
    // The ID of the patient who owns this visit.
    // Must be a positive number.
    [Range(1, int.MaxValue, ErrorMessage = "Please choose a patient.")]
    public int PatientId { get; set; }

    // The ID of the appointment linked to this visit.
    // Optional because a patient may visit the clinic without a prior appointment (Walk-in).
    public int? AppointmentId { get; set; }

    // Optional: when omitted it is derived from AppointmentId.
    [EnumDataType(typeof(VisitSource))]
    public VisitSource? VisitSource { get; set; }
}