using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository.Base;

namespace MediCare.Core.IRepository.IRepository;

public interface IMedicalRecordRepository : IBaseRepository<MedicalRecord>
{
    Task<List<MedicalRecord>> GetByPatientId(int patientId, string includeProperties = "");

    Task<List<MedicalRecord>> GetByPatientAndDoctor(int patientId, int doctorId, string includeProperties = "");
}
