using MediCare.Application.BackEnd.Dto.PatientDto;
using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Patient.Controllers;

[Area("Patient")]
[Authorize(Roles = nameof(UserRolesEnum.Patient))]
public class ProfileController : Controller
{
    private readonly IPatientProfileAppService _profileService;

    public ProfileController(IPatientProfileAppService profileService)
    {
        _profileService = profileService;
    }

    public async Task<IActionResult> Index()
    {
        var response = await _profileService.GetMyProfile();

        ViewBag.Error = response.Code == ResultStatusEnum.Success ? null : response.Message;

        return View(response.Data ?? new());
    }

    [HttpGet]
    public async Task<IActionResult> Edit()
    {
        var response = await _profileService.GetMyProfileForEdit();

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
        {
            TempData["Error"] = response.Message;
            return RedirectToAction(nameof(Index));
        }

        return View(response.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UpdatePatientProfileDto form)
    {
        var response = await _profileService.UpdateMyProfile(form);

        if (response.Code != ResultStatusEnum.Success)
        {
            ViewBag.Error = response.Message;
            return View(form);
        }

        TempData["Success"] = "Your profile was updated.";
        return RedirectToAction(nameof(Index));
    }
}
