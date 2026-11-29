using MediCare.Application.BackEnd.Dto.DoctorTimeOffDto;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Admin;

public class AdminTimeOffViewModel
{
    public List<DoctorTimeOffDto> TimeOff { get; set; } = new();

    public List<DoctorOption> Doctors { get; set; } = new();

    public int DoctorId { get; set; }

    public DateTime StartDate { get; set; } = DateTime.Today;

    public DateTime EndDate { get; set; } = DateTime.Today;

    public string? Reason { get; set; }

    public string? Error { get; set; }

    public class DoctorOption
    {
        public int DoctorId { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}
