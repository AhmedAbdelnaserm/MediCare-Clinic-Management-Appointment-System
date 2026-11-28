using MediCare.Application.BackEnd.Dto.AppointmentDto;
using MediCare.Application.BackEnd.Dto.SlotDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Doctor;

public class DoctorScheduleViewModel
{
    public List<DoctorScheduleItemDto> Items { get; set; } = new();

    public List<ClinicDoctorSlotOverviewDto> SlotOverview { get; set; } = new();

    public int Days { get; set; } = 14;

    public string? Error { get; set; }

    public IEnumerable<IGrouping<string, DoctorScheduleItemDto>> ByClinic =>
        Items.GroupBy(item => string.IsNullOrWhiteSpace(item.ClinicName) ? "Clinic" : item.ClinicName);
}
