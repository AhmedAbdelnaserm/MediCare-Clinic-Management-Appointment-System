using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository;
using MediCare.Infrastructure.Repository.Base;
using MediCare.Infrastructure.Repository.Context;
using System.Linq.Expressions;

namespace MediCare.Infrastructure.Repository.Repository;

public class UploadedAttachmentRepository : BaseRepository<UploadedAttachment>, IUploadedAttachmentRepository
{
    public UploadedAttachmentRepository(ApplicationDbContext appDbContext) : base(appDbContext)
    {
    }

    public override Expression<Func<UploadedAttachment, object>> ColumnsMap(string sortingExpression)
    {
        return sortingExpression?.ToLower() switch
        {
            "creationtime" => x => x.CreationTime,
            _ => x => x.UploadedAttachmentId
        };
    }

    public async Task<UploadedAttachment?> GetAttachment(int uploadedAttachmentId)
    {
        return await FirstOrDefaultAsync(
            attachment => attachment.UploadedAttachmentId == uploadedAttachmentId
                          && attachment.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            "MedicalRecord");
    }

    public async Task<List<UploadedAttachment>> GetByMedicalRecordId(int medicalRecordId)
    {
        return await GetWhereAsync(
            attachment => attachment.MedicalRecordId == medicalRecordId
                          && attachment.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted);
    }
}
