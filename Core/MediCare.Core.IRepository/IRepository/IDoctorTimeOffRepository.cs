using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository.Base;

namespace MediCare.Core.IRepository.IRepository;

public interface IDoctorTimeOffRepository : IBaseRepository<DoctorTimeOff>
{
    Task<List<DoctorTimeOff>> GetByDoctorId(int doctorId);

    /// <summary>Leave rows of the doctor that cover any day between from and to.</summary>
    Task<List<DoctorTimeOff>> GetCovering(int doctorId, DateTime from, DateTime to);
}
