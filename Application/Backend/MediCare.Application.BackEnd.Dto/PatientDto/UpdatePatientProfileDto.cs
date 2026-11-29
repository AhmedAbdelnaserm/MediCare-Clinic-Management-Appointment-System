namespace MediCare.Application.BackEnd.Dto.PatientDto;

/// <summary>Editable fields of the signed-in patient's own profile.</summary>
public class UpdatePatientProfileDto
{
    public string FullName { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    public string? GenderId { get; set; }

    public string? MedicalHistory { get; set; }

    public string? Allergies { get; set; }
}
