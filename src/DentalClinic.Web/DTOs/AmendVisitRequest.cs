// (Phase 2) Amend a completed/cancelled visit: the fields of the new version + why it is being amended

namespace DentalClinic.Web.DTOs;

public class AmendVisitRequest : UpdateVisitRequest
{
    // Required (checked in VisitService so the error has the same shape as the other visit errors).
    public string? AmendmentReason { get; set; }
}
