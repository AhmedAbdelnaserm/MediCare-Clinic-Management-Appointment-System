using MediCare.Application.BackEnd.Dto.ClinicAppointmentDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Patient;

public class PatientBookViewModel
{
    public int DoctorId { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public string SpecializationName { get; set; } = string.Empty;

    public decimal ConsultationFee { get; set; }

    /// <summary>Clinics this doctor works at: clinic id + clinic name.</summary>
    public List<(int Id, string Name)> Clinics { get; set; } = new();

    public int? ClinicId { get; set; }

    public DateTime Date { get; set; } = DateTime.Today;

    public List<ClinicSlotDto> Slots { get; set; } = new();

    public int SlotId { get; set; }

    public string? Error { get; set; }

    /// <summary>Shown when the chosen date was changed, e.g. it was in the past.</summary>
    public string? Info { get; set; }
}

public class PatientRescheduleViewModel
{
    public int AppointmentId { get; set; }

    public int DoctorId { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public string SpecializationName { get; set; } = string.Empty;

    public string ClinicName { get; set; } = string.Empty;

    public DateTime CurrentStartAt { get; set; }

    public DateTime Date { get; set; } = DateTime.Today;

    public List<ClinicSlotDto> Slots { get; set; } = new();

    public int SlotId { get; set; }

    public string? Error { get; set; }

    /// <summary>Shown when the chosen date was changed, e.g. it was in the past.</summary>
    public string? Info { get; set; }
}
