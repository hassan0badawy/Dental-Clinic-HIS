// OWNER: P4 - (Phase 2) what kind of file was uploaded for a patient

namespace DentalClinic.Web.Models.Enums
{
    public enum FileCategory
    {
        Scan,      // X-ray, panoramic, CBCT ...
        Report,    // lab / clinical report
        Referral,  // referral letter to or from another clinic
        Other
    }
}
