using MediCare.Application.BackEnd.Dto.AppointmentDto;
using Microsoft.AspNetCore.Http;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Doctor;

public class DoctorRecordFormViewModel
{
    /// <summary>Set when editing an existing record; 0 when writing a new one.</summary>
    public int RecordId { get; set; }

    public int AppointmentId { get; set; }

    public string? PatientName { get; set; }

    public DateTime VisitAt { get; set; }

    public string? Symptoms { get; set; }

    public string Diagnosis { get; set; } = string.Empty;

    public string? TreatmentNotes { get; set; }

    public string? PrescriptionInstructions { get; set; }

    public List<PrescriptionRowViewModel> PrescriptionItems { get; set; } = new();

    public int AttachmentTypeId { get; set; } = 1;

    public List<IFormFile>? Files { get; set; }

    public List<AppointmentDto> AvailableVisits { get; set; } = new();

    public string? Error { get; set; }
}

public class PrescriptionRowViewModel
{
    public string MedicationName { get; set; } = string.Empty;

    public string? Dosage { get; set; }

    public string? Frequency { get; set; }

    public string? Duration { get; set; }

    public string? Instructions { get; set; }
}
