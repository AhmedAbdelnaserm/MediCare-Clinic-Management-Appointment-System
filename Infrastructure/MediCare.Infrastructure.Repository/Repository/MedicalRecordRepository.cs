using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository;
using MediCare.Infrastructure.Repository.Base;
using MediCare.Infrastructure.Repository.Context;
using System.Linq.Expressions;

namespace MediCare.Infrastructure.Repository.Repository;

public class MedicalRecordRepository : BaseRepository<MedicalRecord>, IMedicalRecordRepository
{
    private const string RecordIncludes =
        "Doctor.User,Doctor.Specialization,Appointment.Slot.ClinicDoctor.Clinic,Prescriptions,Prescriptions.Items";

    public MedicalRecordRepository(ApplicationDbContext appDbContext) : base(appDbContext)
    {
    }

    public override Expression<Func<MedicalRecord, object>> ColumnsMap(string sortingExpression)
    {
        return sortingExpression?.ToLower() switch
        {
            "creationtime" => x => x.CreationTime,
            _ => x => x.MedicalRecordId
        };
    }

    public async Task<List<MedicalRecord>> GetByPatientId(int patientId, string includeProperties = "")
    {
        return await GetWhereAsync(
            record => record.PatientId == patientId && record.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            includeProperties == string.Empty ? RecordIncludes : includeProperties);
    }

    public async Task<List<MedicalRecord>> GetByPatientAndDoctor(int patientId, int doctorId, string includeProperties = "")
    {
        return await GetWhereAsync(
            record => record.PatientId == patientId
                      && record.DoctorId == doctorId
                      && record.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            includeProperties == string.Empty ? RecordIncludes : includeProperties);
    }
}
