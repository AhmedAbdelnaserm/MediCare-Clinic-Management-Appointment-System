using MediCare.Application.BackEnd.Dto.SuperAdminDto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface ISuperAdminDirectoryAppService
{
    Task<(bool Success, string Error, List<SuperAdminDoctorDto> Doctors)> GetDoctors(string? term);

    Task<(bool Success, string Error, SuperAdminDoctorDto? Doctor)> GetDoctor(int doctorId);

    Task<(bool Success, string Error, List<SuperAdminPatientDto> Patients)> GetPatients(string? term);

    Task<(bool Success, string Error, SuperAdminPatientDto? Patient)> GetPatient(int patientId);

    Task<(bool Success, string Error, List<SuperAdminAppointmentDto> Appointments)> GetAppointments(string scope, string? term, int? clinicId);

    Task<(bool Success, string Error, SuperAdminAppointmentDto? Appointment)> GetAppointment(int appointmentId);
}
