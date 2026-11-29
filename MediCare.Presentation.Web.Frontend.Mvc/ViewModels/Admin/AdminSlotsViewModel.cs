using MediCare.Application.BackEnd.Dto.SlotDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Admin;

public class AdminSlotsViewModel
{
    public List<ClinicDoctorSlotOverviewDto> Doctors { get; set; } = new();

    public SlotGenerationResultDto? Result { get; set; }

    public int? ClinicDoctorId { get; set; }

    public int Days { get; set; } = 14;

    public string? Error { get; set; }
}
