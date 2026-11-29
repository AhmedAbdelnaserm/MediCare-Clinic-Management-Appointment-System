namespace MediCare.Application.BackEnd.Dto.MedicalRecordDto;

public class CreateMedicalRecordRequestDto
{
    public int AppointmentId { get; set; }

    public string? Symptoms { get; set; }

    public string Diagnosis { get; set; } = string.Empty;

    public string? TreatmentNotes { get; set; }

    public string? PrescriptionInstructions { get; set; }

    public List<PrescriptionItemRequestDto> PrescriptionItems { get; set; } = new();

    public List<AttachmentUploadDto> Attachments { get; set; } = new();
}

public class PrescriptionItemRequestDto
{
    public string MedicationName { get; set; } = string.Empty;

    public string? Dosage { get; set; }

    public string? Frequency { get; set; }

    public string? Duration { get; set; }

    public string? Instructions { get; set; }
}
