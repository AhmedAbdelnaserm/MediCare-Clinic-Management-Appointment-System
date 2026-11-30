using MediCare.Common.Enum;
using MediCare.Common.Interface;
using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Patient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Patient.Controllers;

[Area("Patient")]
[Authorize(Roles = nameof(UserRolesEnum.Patient))]
public class DoctorsController : Controller
{
    private readonly IDoctorDirectoryAppService _directoryService;

    private readonly IDoctorProfileAppService _doctorProfile;
    private readonly IFileStorageService _fileStorage;

    public DoctorsController(
        IDoctorDirectoryAppService directoryService,
        IDoctorProfileAppService doctorProfile,
        IFileStorageService fileStorage)
    {
        _directoryService = directoryService;
        _doctorProfile = doctorProfile;
        _fileStorage = fileStorage;
    }

    /// <summary>Photo of a bookable doctor; only signed-in patients can load it.</summary>
    [HttpGet]
    public async Task<IActionResult> Photo(int id)
    {
        var key = await _doctorProfile.GetPublicPhotoKey(id);
        if (key == null)
            return NotFound();

        return PhotoResult.From(this, _fileStorage, key);
    }

    public async Task<IActionResult> Index(string? q = null, int? specializationId = null, int? clinicId = null)
    {
        var model = new DoctorSearchViewModel
        {
            Term = q,
            SpecializationId = specializationId,
            ClinicId = clinicId
        };

        var specializations = await _directoryService.GetSpecializations();
        var clinics = await _directoryService.GetClinics();

        model.Specializations = specializations.Data ?? new();
        model.Clinics = clinics.Data ?? new();

        var doctors = await _directoryService.SearchDoctors(q, specializationId, clinicId);

        model.Doctors = doctors.Data ?? new();

        if (doctors.Code != ResultStatusEnum.Success)
            model.Error = doctors.Message;

        // All clinics by default; a search term or clinic filter narrows the list.
        var clinicsResult = await _directoryService.SearchClinics(q);
        model.ClinicResults = (clinicsResult.Data ?? new())
            .Where(clinic => !clinicId.HasValue || clinic.ClinicId == clinicId.Value)
            .ToList();

        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var response = await _directoryService.GetDoctor(id);

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
        {
            TempData["Error"] = response.Message;
            return RedirectToAction(nameof(Index));
        }

        return View(response.Data);
    }
}
