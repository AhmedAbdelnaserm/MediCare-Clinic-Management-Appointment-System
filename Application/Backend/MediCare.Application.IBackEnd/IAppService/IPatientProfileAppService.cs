using MediCare.Application.BackEnd.Dto.PatientDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface IPatientProfileAppService
{
    Task<ResponseDto<PatientProfileDto>> GetMyProfile();

    /// <summary>The signed-in patient's own profile as editable raw values.</summary>
    Task<ResponseDto<UpdatePatientProfileDto>> GetMyProfileForEdit();

    /// <summary>Updates the signed-in patient's own profile, nobody else's.</summary>
    Task<ResponseDto<PatientProfileDto>> UpdateMyProfile(UpdatePatientProfileDto request);
}
