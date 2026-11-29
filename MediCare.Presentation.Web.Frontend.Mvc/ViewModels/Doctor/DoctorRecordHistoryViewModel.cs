using MediCare.Application.BackEnd.Dto.AppointmentDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Doctor;

public class DoctorRecordHistoryViewModel
{
    public List<MedicalRecordDto> Versions { get; set; } = new();

    public string? Error { get; set; }
}
