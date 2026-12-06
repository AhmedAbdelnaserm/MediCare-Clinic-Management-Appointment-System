using MediCare.Application.BackEnd.Dto.AppointmentDto;
using MediCare.Application.BackEnd.Dto.ClinicAppointmentDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface IAppointmentAppService
{
    /// <summary>Appointments of the signed in doctor. scope: today | upcoming | past | all</summary>
    Task<ResponseDto<List<AppointmentDto>>> GetMyDoctorAppointments(string? scope = null, int? statusId = null);

    /// <summary>Appointments of the signed in patient. scope: today | upcoming | past | all</summary>
    Task<ResponseDto<List<AppointmentDto>>> GetMyPatientAppointments(string? scope = null);

    /// <summary>One of the signed-in patient's own appointments, nothing else's.</summary>
    Task<ResponseDto<PatientAppointmentDetailsDto>> GetMyAppointmentDetails(int appointmentId);

    /// <summary>Free future slots for one doctor, optionally narrowed to one clinic and one day.</summary>
    Task<ResponseDto<List<ClinicSlotDto>>> GetMyBookableSlots(int doctorId, int? clinicId = null, DateTime? date = null);

    /// <summary>Books a free slot for the signed-in patient.</summary>
    Task<ResponseDto<AppointmentDto>> BookMyAppointment(int slotId);

    /// <summary>Moves one of the signed-in patient's own confirmed appointments to a new slot with the same doctor.</summary>
    Task<ResponseDto<AppointmentDto>> RescheduleMyAppointment(int appointmentId, int newSlotId);

    /// <summary>Cancels one of the signed-in patient's own confirmed, future appointments and frees its slot.</summary>
    Task<ResponseDto<bool>> CancelMyAppointment(int appointmentId, string? reason = null);

    /// <summary>Working hours of the signed in doctor grouped by clinic.</summary>
    /// <summary>Marks one of the doctor's own visits Completed or No Show.</summary>
    Task<ResponseDto<bool>> CloseMyAppointment(int appointmentId, int statusId);

    Task<ResponseDto<List<DoctorScheduleItemDto>>> GetMyDoctorSchedule();

    /// <summary>Patients who booked at least one appointment with the signed in doctor.</summary>
    Task<ResponseDto<List<DoctorPatientDto>>> GetMyDoctorPatients(string? term = null);
}
