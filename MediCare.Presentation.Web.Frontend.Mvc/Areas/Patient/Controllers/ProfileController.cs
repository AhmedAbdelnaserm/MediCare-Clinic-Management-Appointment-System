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

    [HttpGet]
    public IActionResult Index() => RedirectToAction("Index", "Dashboard", new { area = "Patient" });

    [HttpGet]
    public async Task<IActionResult> EditPanel()
    {
        var response = await _profileService.GetMyProfileForEdit();
        if (response.Code != ResultStatusEnum.Success || response.Data == null)
            return NotFound();

        return PartialView("_PatientEditPanel", response.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile(UpdatePatientProfileDto form)
    {
        if (string.IsNullOrWhiteSpace(form.FullName) || string.IsNullOrWhiteSpace(form.Phone))
            return ProfileActionResult(false, "", "Full name and phone are required.");

        if (form.FullName.Length > 200 || form.Phone.Length > 20 ||
            (form.MedicalHistory?.Length ?? 0) > 2000 || (form.Allergies?.Length ?? 0) > 2000)
            return ProfileActionResult(false, "", "Some profile details are longer than allowed.");

        var response = await _profileService.UpdateMyProfile(form);
        return ProfileActionResult(
            response.Code == ResultStatusEnum.Success,
            "Your profile was updated.",
            response.Message);
    }

    private IActionResult ProfileActionResult(bool succeeded, string successMessage, string? errorMessage)
    {
        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return succeeded
                ? Json(new { success = true, message = successMessage })
                : BadRequest(new { success = false, message = errorMessage ?? "Your profile could not be updated." });
        }

        if (succeeded)
            TempData["Success"] = successMessage;
        else
            TempData["Error"] = errorMessage ?? "Your profile could not be updated.";

        return RedirectToAction(nameof(Index));
    }
}
