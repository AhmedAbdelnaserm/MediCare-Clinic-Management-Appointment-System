using MediCare.Application.BackEnd.Dto.AppointmentDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Doctor;

public class DoctorRecordsViewModel
{
    public string? Term { get; set; }

    public List<MedicalRecordDto> Records { get; set; } = new();

    public string? Error { get; set; }
}
