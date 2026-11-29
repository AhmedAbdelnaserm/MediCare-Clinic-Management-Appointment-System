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
}
