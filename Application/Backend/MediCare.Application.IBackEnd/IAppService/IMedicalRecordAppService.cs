using MediCare.Application.BackEnd.Dto.AppointmentDto;
using MediCare.Application.BackEnd.Dto.MedicalRecordDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface IMedicalRecordAppService
{
    /// <summary>Records of one patient, used by a doctor who treated that patient.</summary>
    Task<ResponseDto<List<MedicalRecordDto>>> GetPatientRecords(int patientId);

    /// <summary>Records the signed in doctor wrote, newest first.</summary>
    Task<ResponseDto<List<MedicalRecordDto>>> GetMyDoctorRecords(string? term = null);

    /// <summary>Records of the signed in patient.</summary>
    Task<ResponseDto<List<MedicalRecordDto>>> GetMyPatientRecords();

    /// <summary>Writes the record of a finished visit, with its prescription and files.</summary>
    Task<ResponseDto<MedicalRecordDto>> CreateRecord(CreateMedicalRecordRequestDto request);

    /// <summary>One version of one record written by the signed in doctor.</summary>
    Task<ResponseDto<MedicalRecordDto>> GetMyDoctorRecord(int recordId);

    /// <summary>Every version of one record, newest first, for the signed in doctor.</summary>
    Task<ResponseDto<List<MedicalRecordDto>>> GetRecordHistory(int recordId);

    /// <summary>Saves an edited record as a new version; the old version stays in the history.</summary>
    Task<ResponseDto<MedicalRecordDto>> ReviseRecord(int recordId, CreateMedicalRecordRequestDto request);

    /// <summary>Resolves one attachment for download, only for its doctor or its patient.</summary>
    Task<ResponseDto<AttachmentDownloadDto>> GetAttachment(int uploadedAttachmentId);
}
