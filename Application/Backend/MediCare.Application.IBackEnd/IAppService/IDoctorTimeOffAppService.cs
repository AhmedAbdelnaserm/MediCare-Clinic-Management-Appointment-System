using MediCare.Application.BackEnd.Dto.DoctorTimeOffDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface IDoctorTimeOffAppService
{
    Task<ResponseDto<List<DoctorTimeOffDto>>> GetMyClinicTimeOff();

    Task<ResponseDto<DoctorTimeOffResultDto>> Create(CreateDoctorTimeOffRequestDto request);

    Task<ResponseDto<bool>> Delete(int doctorTimeOffId);
}
