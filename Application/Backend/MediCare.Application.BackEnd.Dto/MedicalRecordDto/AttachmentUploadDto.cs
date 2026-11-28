namespace MediCare.Application.BackEnd.Dto.MedicalRecordDto;

public class AttachmentUploadDto
{
    public string FileName { get; set; } = string.Empty;

    public string? ContentType { get; set; }

    public long Length { get; set; }

    public Stream? Content { get; set; }

    public int AttachmentTypeId { get; set; } = 1;
}
