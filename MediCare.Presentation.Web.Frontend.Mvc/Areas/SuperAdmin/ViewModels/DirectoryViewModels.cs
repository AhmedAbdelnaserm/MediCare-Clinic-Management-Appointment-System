using MediCare.Application.BackEnd.Dto.SuperAdminDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.SuperAdmin.ViewModels;

public class SuperAdminDoctorsIndexViewModel
{
    public string? Name { get; set; }

    public string? Specialization { get; set; }

    public string? Clinic { get; set; }

    public string? Email { get; set; }

    public List<string> SpecializationOptions { get; set; } = new();

    public List<string> ClinicOptions { get; set; } = new();

    public bool HasFilters => !string.IsNullOrWhiteSpace(Name) || !string.IsNullOrWhiteSpace(Specialization)
        || !string.IsNullOrWhiteSpace(Clinic) || !string.IsNullOrWhiteSpace(Email);

    public List<SuperAdminDoctorDto> Doctors { get; set; } = new();

    public string? Error { get; set; }
}

public class SuperAdminPatientsIndexViewModel
{
    public string? Name { get; set; }

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public bool HasFilters => !string.IsNullOrWhiteSpace(Name) || !string.IsNullOrWhiteSpace(Email) || !string.IsNullOrWhiteSpace(Phone);

    public List<SuperAdminPatientDto> Patients { get; set; } = new();

    public string? Error { get; set; }
}

public class SuperAdminAppointmentsIndexViewModel
{
    public string Scope { get; set; } = "upcoming";

    public string? Patient { get; set; }

    public string? Doctor { get; set; }

    public string? Clinic { get; set; }

    public List<string> ClinicOptions { get; set; } = new();

    public bool HasFilters => !string.IsNullOrWhiteSpace(Patient) || !string.IsNullOrWhiteSpace(Doctor) || !string.IsNullOrWhiteSpace(Clinic);

    public List<SuperAdminAppointmentDto> Appointments { get; set; } = new();

    public string? Error { get; set; }
}
