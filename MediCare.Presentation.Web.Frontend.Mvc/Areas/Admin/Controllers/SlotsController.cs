using MediCare.Application.BackEnd.Dto.SlotDto;
using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = nameof(UserRolesEnum.ClinicAdmin))]
public class SlotsController : Controller
{
    private readonly ISlotGenerationAppService _slots;

    public SlotsController(ISlotGenerationAppService slots)
    {
        _slots = slots;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? clinicDoctorId, int days = 14)
    {
        var model = await BuildModelAsync(clinicDoctorId, days, null);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Preview(int? clinicDoctorId, int days)
    {
        var response = await _slots.Preview(BuildRequest(clinicDoctorId, days));

        var model = await BuildModelAsync(clinicDoctorId, days, response.Data);

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View("Index", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(int? clinicDoctorId, int days)
    {
        var response = await _slots.Generate(BuildRequest(clinicDoctorId, days));

        TempData[response.Code == ResultStatusEnum.Success ? "Success" : "Error"] = response.Message;

        return RedirectToAction(nameof(Index), new { clinicDoctorId, days });
    }

    private static GenerateSlotsRequestDto BuildRequest(int? clinicDoctorId, int days)
    {
        return new GenerateSlotsRequestDto
        {
            ClinicDoctorId = clinicDoctorId,
            Days = days <= 0 ? 14 : days
        };
    }

    private async Task<AdminSlotsViewModel> BuildModelAsync(int? clinicDoctorId, int days, SlotGenerationResultDto? result)
    {
        var model = new AdminSlotsViewModel
        {
            ClinicDoctorId = clinicDoctorId,
            Days = days <= 0 ? 14 : days,
            Result = result
        };

        var overview = await _slots.GetOverview(model.Days);

        if (overview.Code == ResultStatusEnum.Success && overview.Data != null)
            model.Doctors = overview.Data;
        else
            model.Error = overview.Message;

        return model;
    }
}
