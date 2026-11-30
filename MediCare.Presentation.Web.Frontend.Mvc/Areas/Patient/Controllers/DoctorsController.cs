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

    public async Task<IActionResult> Index(
        string? q = null, int? specializationId = null, int? clinicId = null, int? cityId = null, int? areaId = null,
        int? page = null, int? clinicPage = null, int? pageSize = null)
    {
        var specializations = await _directoryService.GetSpecializations();
        var clinics = await _directoryService.GetClinics();
        var cities = await _directoryService.GetCityOptions();
        var areas = await _directoryService.GetAreaOptions();

        var areaOptions = areas.Data ?? new();

        // An area on its own (an old link) brings its city along, so the two filters never disagree.
        if (areaId.HasValue)
        {
            var chosen = areaOptions.FirstOrDefault(area => area.Id == areaId.Value);

            if (chosen == null)
                areaId = null;
            else if (!cityId.HasValue || cityId.Value != chosen.CityId)
                cityId = chosen.CityId;
        }

        var model = new DoctorSearchViewModel
        {
            Term = q,
            SpecializationId = specializationId,
            ClinicId = clinicId,
            CityId = cityId,
            AreaId = areaId,
            Specializations = specializations.Data ?? new(),
            Clinics = clinics.Data ?? new(),
            Cities = cities.Data ?? new(),
            Areas = areaOptions
        };

        var doctors = await _directoryService.SearchDoctors(null, specializationId, clinicId);
        var foundDoctors = doctors.Data ?? new();

        // The first field is the doctor's name only; every other filter has its own field.
        if (!string.IsNullOrWhiteSpace(q))
        {
            var nameNeedle = q.Trim();
            foundDoctors = foundDoctors
                .Where(doctor => (doctor.DoctorName ?? string.Empty).Contains(nameNeedle, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var allClinics = (await _directoryService.SearchClinics(null)).Data ?? new();

        var clinicsInScope = allClinics
            .Where(clinic => !cityId.HasValue || clinic.CityId == cityId.Value)
            .Where(clinic => !areaId.HasValue || clinic.AreaId == areaId.Value)
            .ToList();

        if (cityId.HasValue || areaId.HasValue)
        {
            var clinicIdsInScope = clinicsInScope.Select(clinic => clinic.ClinicId).ToHashSet();

            foundDoctors = foundDoctors.Where(doctor => doctor.ClinicIds.Any(clinicIdsInScope.Contains)).ToList();
        }

        if (doctors.Code != ResultStatusEnum.Success)
            model.Error = doctors.Message;

        var pageParams = new[] { "page", "clinicPage" };

        var pagedDoctors = Paging.Paginate(foundDoctors, page, pageSize, "page", pageParams);
        model.Doctors = pagedDoctors.Items;
        model.DoctorPager = pagedDoctors.Pager;

        // All clinics by default; the clinic, city and area filters narrow the list.
        var pagedClinics = Paging.Paginate(
            clinicsInScope.Where(clinic => !clinicId.HasValue || clinic.ClinicId == clinicId.Value),
            clinicPage, pageSize, "clinicPage", pageParams);
        model.ClinicResults = pagedClinics.Items;
        model.ClinicPager = pagedClinics.Pager;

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
