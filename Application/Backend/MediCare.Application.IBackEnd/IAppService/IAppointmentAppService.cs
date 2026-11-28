using MediCare.Application.BackEnd.Dto.AppointmentDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface IAppointmentAppService
{
    /// <summary>Appointments of the signed in doctor. scope: today | upcoming | past | all</summary>
    Task<ResponseDto<List<AppointmentDto>>> GetMyDoctorAppointments(string? scope = null, int? statusId = null);

    /// <summary>Appointments of the signed in patient. scope: today | upcoming | past | all</summary>
    Task<ResponseDto<List<AppointmentDto>>> GetMyPatientAppointments(string? scope = null);

    /// <summary>Working hours of the signed in doctor grouped by clinic.</summary>
    Task<ResponseDto<List<DoctorScheduleItemDto>>> GetMyDoctorSchedule();

    /// <summary>Patients who booked at least one appointment with the signed in doctor.</summary>
    Task<ResponseDto<List<DoctorPatientDto>>> GetMyDoctorPatients(string? term = null);
}
