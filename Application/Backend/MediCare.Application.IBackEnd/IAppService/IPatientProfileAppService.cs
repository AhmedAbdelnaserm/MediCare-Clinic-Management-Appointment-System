using MediCare.Application.BackEnd.Dto.PatientDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface IPatientProfileAppService
{
    Task<ResponseDto<PatientProfileDto>> GetMyProfile();
}
