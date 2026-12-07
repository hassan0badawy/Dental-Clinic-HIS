// OWNER: P4 - el patient ely bterga3 lel frontend (feha PhotoUrl)

using System.Globalization;
using DentalClinic.Web.Models;

namespace DentalClinic.Web.DTOs;

public sealed record PatientResponse(
    int PatientId,
    string FullName,
    string DateOfBirth,
    string? Gender,
    string Phone,
    string? Email,
    string? Address,
    string? PhotoUrl)
{
    public static PatientResponse FromPatient(Patient patient) =>
        new(
            patient.PatientId,
            patient.FullName,
            patient.DateOfBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            patient.Gender,
            patient.Phone,
            patient.Email,
            patient.Address,
            patient.PhotoPath);
}
