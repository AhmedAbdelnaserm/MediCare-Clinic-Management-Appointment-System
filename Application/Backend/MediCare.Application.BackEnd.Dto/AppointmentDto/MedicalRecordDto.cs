namespace MediCare.Application.BackEnd.Dto.AppointmentDto;

public class MedicalRecordDto
{
    public int MedicalRecordId { get; set; }

    public int AppointmentId { get; set; }

    public int PatientId { get; set; }

    public int DoctorId { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public string PatientGender { get; set; } = string.Empty;

    public DateOnly? PatientDateOfBirth { get; set; }

    public bool IsCurrent { get; set; }

    public int? RootRecordId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime VisitAt { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public string SpecializationName { get; set; } = string.Empty;

    public string ClinicName { get; set; } = string.Empty;



    /// <summary>What the visit costs, so the record page can show the price.</summary>
    public decimal ConsultationFee { get; set; }

    public string? Symptoms { get; set; }

    public string Diagnosis { get; set; } = string.Empty;

    public string? TreatmentNotes { get; set; }

    public string? PrescriptionInstructions { get; set; }

    public List<PrescriptionItemDto> PrescriptionItems { get; set; } = new();

    public List<MedicalRecordAttachmentDto> Attachments { get; set; } = new();

    public int PrescriptionsCount { get; set; }
}

public class PrescriptionItemDto
{
    public string MedicationName { get; set; } = string.Empty;

    public string? Dosage { get; set; }

    public string? Frequency { get; set; }

    public string? Duration { get; set; }

    public string? Instructions { get; set; }
}

public class MedicalRecordAttachmentDto
{
    public int UploadedAttachmentId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public int AttachmentTypeId { get; set; }

    public string AttachmentTypeName { get; set; } = string.Empty;
}
