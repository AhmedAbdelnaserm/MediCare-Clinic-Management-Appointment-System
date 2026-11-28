using MediCare.Application.BackEnd.Dto.SlotDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

/// <summary>
/// Builds clinic doctor slots from the working hours that are already saved,
/// without touching any table other than Slots. A clinic admin only reaches the
/// doctors of their own clinic, a doctor only their own clinic doctor rows.
/// </summary>
public interface ISlotGenerationAppService
{
    /// <summary>Slot availability per doctor for the coming days, for the signed in user's scope.</summary>
    Task<ResponseDto<List<ClinicDoctorSlotOverviewDto>>> GetOverview(int days = 14);

    /// <summary>What generating the range would change, without saving anything.</summary>
    Task<ResponseDto<SlotGenerationResultDto>> Preview(GenerateSlotsRequestDto request);

    /// <summary>Generates the range and saves it.</summary>
    Task<ResponseDto<SlotGenerationResultDto>> Generate(GenerateSlotsRequestDto request);
}
