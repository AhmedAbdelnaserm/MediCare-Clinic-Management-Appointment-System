using MediCare.Application.BackEnd.Dto.SuperAdminDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.SuperAdmin.ViewModels;

public class SuperAdminDoctorsIndexViewModel
{
    public string? Term { get; set; }

    public List<SuperAdminDoctorDto> Doctors { get; set; } = new();

    public string? Error { get; set; }
}

public class SuperAdminPatientsIndexViewModel
{
    public string? Term { get; set; }

    public List<SuperAdminPatientDto> Patients { get; set; } = new();

    public string? Error { get; set; }
}

public class SuperAdminAppointmentsIndexViewModel
{
    public string Scope { get; set; } = "upcoming";

    public string? Term { get; set; }

    public List<SuperAdminAppointmentDto> Appointments { get; set; } = new();

    public string? Error { get; set; }
}
