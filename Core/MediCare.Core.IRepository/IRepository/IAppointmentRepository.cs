using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository.Base;

namespace MediCare.Core.IRepository.IRepository;

public interface IAppointmentRepository : IBaseRepository<Appointment>
{
    Task<Appointment?> GetAppointment(int appointmentId, string includeProperties = "");

    Task<List<Appointment>> GetByDoctorId(int doctorId, string includeProperties = "");

    Task<List<Appointment>> GetByPatientId(int patientId, string includeProperties = "");

    Task<List<Appointment>> GetByClinicId(int clinicId, string includeProperties = "");
}
