using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository;
using MediCare.Infrastructure.Repository.Base;
using MediCare.Infrastructure.Repository.Context;
using System.Linq.Expressions;

namespace MediCare.Infrastructure.Repository.Repository;

public class DoctorTimeOffRepository : BaseRepository<DoctorTimeOff>, IDoctorTimeOffRepository
{
    public DoctorTimeOffRepository(ApplicationDbContext context) : base(context)
    {
    }

    public override Expression<Func<DoctorTimeOff, object>> ColumnsMap(string sortingExpression)
    {
        return sortingExpression?.ToLower() switch
        {
            "startdate" => x => x.StartDate,
            "enddate" => x => x.EndDate,
            _ => x => x.DoctorTimeOffId
        };
    }

    public Task<List<DoctorTimeOff>> GetByDoctorId(int doctorId)
    {
        return GetWhereAsync(x =>
            x.DoctorId == doctorId &&
            x.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            "Doctor.User,Doctor.Specialization");
    }

    public Task<List<DoctorTimeOff>> GetCovering(int doctorId, DateTime from, DateTime to)
    {
        var fromDate = from.Date;
        var toDate = to.Date;

        return GetWhereAsync(x =>
            x.DoctorId == doctorId &&
            x.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted &&
            x.StartDate <= toDate &&
            x.EndDate >= fromDate);
    }
}
