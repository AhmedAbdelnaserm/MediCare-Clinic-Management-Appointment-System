using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository;
using MediCare.Infrastructure.Repository.Base;
using MediCare.Infrastructure.Repository.Context;
using System.Linq.Expressions;

namespace MediCare.Infrastructure.Repository.Repository;

public class PatientRepository : BaseRepository<Patient>, IPatientRepository
{
    public PatientRepository(ApplicationDbContext appDbContext) : base(appDbContext)
    {
    }

    public override Expression<Func<Patient, object>> ColumnsMap(string sortingExpression)
    {
        return sortingExpression?.ToLower() switch
        {
            "creationtime" => x => x.CreationTime,
            _ => x => x.PatientId
        };
    }

    public async Task<Patient?> GetPatient(int patientId, string includeProperties = "")
    {
        return await FirstOrDefaultAsync(
            patient => patient.PatientId == patientId
                       && patient.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            includeProperties == string.Empty ? "User" : includeProperties);
    }

    public async Task<Patient?> GetByUserId(string userId, string includeProperties = "")
    {
        return await FirstOrDefaultAsync(
            patient => patient.UserId == userId
                       && patient.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            includeProperties == string.Empty ? "User" : includeProperties);
    }

    public async Task<List<Patient>> GetPatients(string includeProperties = "")
    {
        return await GetWhereAsync(
            patient => patient.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            includeProperties == string.Empty ? "User" : includeProperties);
    }
}
