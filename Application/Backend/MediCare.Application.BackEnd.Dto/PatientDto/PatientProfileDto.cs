namespace MediCare.Application.BackEnd.Dto.PatientDto;

public class PatientProfileDto
{
    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string? DateOfBirth { get; set; }

    public string Gender { get; set; } = string.Empty;

    public string? MedicalHistory { get; set; }

    public string? Allergies { get; set; }

    public DateTime JoinedAt { get; set; }

    public int AppointmentCount { get; set; }

    public int RecordCount { get; set; }
}
