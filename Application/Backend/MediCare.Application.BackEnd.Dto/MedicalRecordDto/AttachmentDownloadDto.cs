namespace MediCare.Application.BackEnd.Dto.MedicalRecordDto;

public class AttachmentDownloadDto
{
    public string StorageKey { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/octet-stream";
}
