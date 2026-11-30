using MediCare.Application.BackEnd.Dto.AppointmentDto;
using MediCare.Application.BackEnd.Dto.ClinicAppointmentDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Admin;

public class ClinicAppointmentsViewModel
{
    public string Scope { get; set; } = "today";

    public int? StatusId { get; set; }

    public string? Patient { get; set; }

    public string? Doctor { get; set; }

    public List<AppointmentDto> Appointments { get; set; } = new();

    public string? Error { get; set; }
}

public class ClinicPatientsViewModel
{
    public string? Name { get; set; }

    public string? Phone { get; set; }

    public List<ClinicPatientDto> Patients { get; set; } = new();

    public string? Error { get; set; }
}

public class ClinicBookViewModel
{
    public int PatientId { get; set; }

    public int SlotId { get; set; }

    public DateTime Date { get; set; } = DateTime.Today;

    public string? Phone { get; set; }

    public int? DoctorId { get; set; }

    public bool PatientSearched { get; set; }

    public ClinicPatientDto? Patient { get; set; }

    public string? WalkInName { get; set; }

    public string? WalkInGenderId { get; set; }

    public List<MediCare.Application.BackEnd.Dto.ClinicDoctorDto.ClinicDoctorDto> Doctors { get; set; } = new();

    public List<ClinicSlotDto> Slots { get; set; } = new();

    public string? Error { get; set; }
}
