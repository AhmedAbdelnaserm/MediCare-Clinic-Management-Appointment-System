using MediCare.Application.BackEnd.Dto.SlotDto;
using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Doctor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Doctor.Controllers;

[Area("Doctor")]
[Authorize(Roles = nameof(UserRolesEnum.Doctor))]
public class ScheduleController : Controller
{
    private readonly IAppointmentAppService _appointmentService;
    private readonly ISlotGenerationAppService _slots;

    public ScheduleController(IAppointmentAppService appointmentService, ISlotGenerationAppService slots)
    {
        _appointmentService = appointmentService;
        _slots = slots;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int days = 14)
    {
        var model = new DoctorScheduleViewModel { Days = days <= 0 ? 14 : days };

        var response = await _appointmentService.GetMyDoctorSchedule();

        model.Items = response.Data ?? new();

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        var overview = await _slots.GetOverview(model.Days);

        if (overview.Code == ResultStatusEnum.Success && overview.Data != null)
            model.SlotOverview = overview.Data;

        return View(model);
    }

    /// <summary>
    /// Opens slots for the signed in doctor's own clinics only; the service
    /// resolves the doctor from the session, never from the request.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(int? clinicDoctorId, int days)
    {
        var response = await _slots.Generate(new GenerateSlotsRequestDto
        {
            ClinicDoctorId = clinicDoctorId,
            Days = days <= 0 ? 14 : days
        });

        TempData[response.Code == ResultStatusEnum.Success ? "Success" : "Error"] = response.Message;

        return RedirectToAction(nameof(Index), new { days });
    }
}
