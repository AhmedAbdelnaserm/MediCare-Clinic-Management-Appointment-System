using MediCare.Application.BackEnd.Dto.AppointmentDto;
using MediCare.Application.BackEnd.Dto.ClinicAppointmentDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface IClinicAppointmentAppService
{
    /// <summary>Appointments at the signed in clinic admin's clinic. scope: today | upcoming | past | all</summary>
    Task<ResponseDto<List<AppointmentDto>>> GetClinicAppointments(string? scope = null, int? statusId = null, string? term = null);

    /// <summary>Patients who have at least one appointment at that clinic.</summary>
    Task<ResponseDto<List<ClinicPatientDto>>> GetClinicPatients(string? term = null);

    Task<ResponseDto<ClinicPatientDto?>> FindPatientByPhone(string phone);

    Task<ResponseDto<ClinicPatientDto>> CreateWalkInPatient(CreateWalkInPatientDto request);

    /// <summary>Free slots at the clinic, optionally for one doctor and one day.</summary>
    Task<ResponseDto<List<ClinicSlotDto>>> GetBookableSlots(int? doctorId = null, DateTime? date = null);

    /// <summary>Books a free slot at the clinic for an existing patient.</summary>
    Task<ResponseDto<AppointmentDto>> BookAppointment(BookClinicAppointmentRequestDto request);

    /// <summary>Cancels an appointment at the clinic and frees its slot.</summary>
    Task<ResponseDto<bool>> CancelAppointment(int appointmentId, string? reason = null);

    /// <summary>Marks a visit at this clinic Completed or No Show.</summary>
    Task<ResponseDto<bool>> UpdateAppointmentStatus(int appointmentId, int statusId);
}
