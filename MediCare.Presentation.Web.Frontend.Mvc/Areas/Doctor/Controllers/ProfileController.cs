using MediCare.Common.Enum;
using MediCare.Common.Interface;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Doctor.Controllers;

/// <summary>
/// The signed-in doctor's own bio and photo. The doctor is never taken from
/// the URL or the form; the service resolves it from the session.
/// </summary>
[Area("Doctor")]
[Authorize(Roles = nameof(UserRolesEnum.Doctor))]
public class ProfileController : Controller
{
    private readonly IDoctorProfileAppService _profile;
    private readonly IFileStorageService _fileStorage;

    public ProfileController(IDoctorProfileAppService profile, IFileStorageService fileStorage)
    {
        _profile = profile;
        _fileStorage = fileStorage;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return RedirectToAction("Index", "Dashboard", new { area = "Doctor" });
    }

    [HttpGet]
    public async Task<IActionResult> EditPanel()
    {
        var response = await _profile.GetMyProfile();
        if (response.Code != ResultStatusEnum.Success || response.Data == null)
            return NotFound();

        return PartialView("_DoctorEditPanel", response.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> SaveProfile(string? bio, IFormFile? photo, bool removePhoto = false)
    {
        if ((bio ?? string.Empty).Length > 1000)
            return ProfileActionResult(false, "", "The bio can be at most 1000 characters.");

        if (photo is { Length: > 0 })
        {
            await using var stream = photo.OpenReadStream();
            var photoResponse = await _profile.SetMyPhoto(stream, photo.Length);
            if (photoResponse.Code != ResultStatusEnum.Success)
                return ProfileActionResult(false, "", photoResponse.Message);
        }
        else if (removePhoto)
        {
            var photoResponse = await _profile.RemoveMyPhoto();
            if (photoResponse.Code != ResultStatusEnum.Success)
                return ProfileActionResult(false, "", photoResponse.Message);
        }

        var bioResponse = await _profile.UpdateMyBio(bio);
        return ProfileActionResult(
            bioResponse.Code == ResultStatusEnum.Success,
            "Your profile was saved.",
            bioResponse.Message);
    }

    [HttpGet]
    public async Task<IActionResult> Photo()
    {
        var key = await _profile.GetMyPhotoKey();
        if (key == null)
            return NotFound();

        return PhotoResult.From(this, _fileStorage, key);
    }

    private IActionResult ProfileActionResult(bool succeeded, string successMessage, string? errorMessage)
    {
        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return succeeded
                ? Json(new { success = true, message = successMessage })
                : BadRequest(new { success = false, message = errorMessage ?? "The profile could not be updated." });
        }

        if (succeeded)
            TempData["Success"] = successMessage;
        else
            TempData["Error"] = errorMessage ?? "The profile could not be updated.";

        return RedirectToAction("Index", "Dashboard", new { area = "Doctor" });
    }
}
