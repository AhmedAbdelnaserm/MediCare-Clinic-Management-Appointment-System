using MediCare.Application.BackEnd.Dto.DoctorDto;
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
    public async Task<IActionResult> Index()
    {
        var response = await _profile.GetMyProfile();

        ViewBag.Error = response.Code == ResultStatusEnum.Success ? null : response.Message;

        return View(response.Data ?? new DoctorProfileDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBio(string? bio)
    {
        var response = await _profile.UpdateMyBio(bio);

        if (response.Code == ResultStatusEnum.Success)
            TempData["Success"] = "Your bio was saved.";
        else
            TempData["Error"] = response.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> UploadPhoto(IFormFile? photo)
    {
        if (photo == null || photo.Length == 0)
        {
            TempData["Error"] = "Please choose a photo first.";
            return RedirectToAction(nameof(Index));
        }

        await using var stream = photo.OpenReadStream();
        var response = await _profile.SetMyPhoto(stream, photo.Length);

        if (response.Code == ResultStatusEnum.Success)
            TempData["Success"] = "Your photo was updated.";
        else
            TempData["Error"] = response.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemovePhoto()
    {
        var response = await _profile.RemoveMyPhoto();

        if (response.Code == ResultStatusEnum.Success)
            TempData["Success"] = "Your photo was removed.";
        else
            TempData["Error"] = response.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Photo()
    {
        var key = await _profile.GetMyPhotoKey();
        if (key == null)
            return NotFound();

        return PhotoResult.From(this, _fileStorage, key);
    }
}
