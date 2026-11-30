using MediCare.Application.BackEnd.Dto.AppointmentDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Doctor;

public class DoctorAppointmentsViewModel
{
    public string Scope { get; set; } = "upcoming";

    public int? StatusId { get; set; }

    public string? Patient { get; set; }

    public List<AppointmentDto> Appointments { get; set; } = new();

    public string? Error { get; set; }
}
