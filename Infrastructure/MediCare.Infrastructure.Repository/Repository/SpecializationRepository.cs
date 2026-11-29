using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository;
using MediCare.Infrastructure.Repository.Base;
using MediCare.Infrastructure.Repository.Context;
using System.Linq.Expressions;

namespace MediCare.Infrastructure.Repository.Repository;

public class SpecializationRepository : BaseRepository<Specialization>, ISpecializationRepository
{
    public SpecializationRepository(ApplicationDbContext appDbContext) : base(appDbContext)
    {
    }

    public override Expression<Func<Specialization, object>> ColumnsMap(string sortingExpression)
    {
        return sortingExpression?.ToLower() switch
        {
            "enname" => x => x.EnName,
            _ => x => x.SpecializationId
        };
    }

    public async Task<List<Specialization>> GetSpecializations()
    {
        return await GetWhereAsync(
            specialization => specialization.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted);
    }
}
