using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository.Base;

namespace MediCare.Core.IRepository.IRepository;

public interface IUploadedAttachmentRepository : IBaseRepository<UploadedAttachment>
{
    Task<UploadedAttachment?> GetAttachment(int uploadedAttachmentId);

    Task<List<UploadedAttachment>> GetByMedicalRecordId(int medicalRecordId);
}
