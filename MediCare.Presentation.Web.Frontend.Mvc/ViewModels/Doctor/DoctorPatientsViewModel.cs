using MediCare.Application.BackEnd.Dto.AppointmentDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Doctor;

public class DoctorPatientsViewModel
{
    public string? Term { get; set; }

    public List<DoctorPatientDto> Patients { get; set; } = new();

    public string? Error { get; set; }
}

public class DoctorPatientFileViewModel
{
    public DoctorPatientDto? Patient { get; set; }

    public List<MedicalRecordDto> Records { get; set; } = new();

    public List<AppointmentDto> Appointments { get; set; } = new();

    public string? Error { get; set; }
}
