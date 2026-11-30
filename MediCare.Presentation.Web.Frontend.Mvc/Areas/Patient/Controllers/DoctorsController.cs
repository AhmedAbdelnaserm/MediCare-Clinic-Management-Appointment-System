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

    public async Task<IActionResult> Index(string? q = null, int? specializationId = null, int? clinicId = null, int? areaId = null)
    {
        var model = new DoctorSearchViewModel
        {
            Term = q,
            SpecializationId = specializationId,
            ClinicId = clinicId,
            AreaId = areaId
        };

        var specializations = await _directoryService.GetSpecializations();
        var clinics = await _directoryService.GetClinics();

        model.Specializations = specializations.Data ?? new();
        model.Clinics = clinics.Data ?? new();

        var doctors = await _directoryService.SearchDoctors(null, specializationId, clinicId);

        model.Doctors = doctors.Data ?? new();

        // The first field is the doctor's name only; specialization, area and clinic have their own fields.
        if (!string.IsNullOrWhiteSpace(q))
        {
            var nameNeedle = q.Trim();
            model.Doctors = model.Doctors
                .Where(doctor => (doctor.DoctorName ?? string.Empty).Contains(nameNeedle, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        // Area options come from the areas that actually have clinics.
        var allClinics = (await _directoryService.SearchClinics(null)).Data ?? new();

        model.Areas = allClinics
            .Where(clinic => clinic.AreaId > 0 && !string.IsNullOrWhiteSpace(clinic.AreaName))
            .GroupBy(clinic => clinic.AreaId)
            .Select(group => new MediCare.Common.Dto.TextValueBindingResponseDto
            {
                Id = group.Key,
                Name = string.IsNullOrWhiteSpace(group.First().CityName)
                    ? group.First().AreaName
                    : $"{group.First().AreaName} ({group.First().CityName})"
            })
            .OrderBy(area => area.Name)
            .ToList();

        if (areaId.HasValue)
        {
            var clinicIdsInArea = allClinics.Where(clinic => clinic.AreaId == areaId.Value).Select(clinic => clinic.ClinicId).ToHashSet();

            model.Doctors = model.Doctors.Where(doctor => doctor.ClinicIds.Any(clinicIdsInArea.Contains)).ToList();
        }

        if (doctors.Code != ResultStatusEnum.Success)
            model.Error = doctors.Message;

        // All clinics by default; a search term or clinic filter narrows the list.
        var clinicsResult = await _directoryService.SearchClinics(null);
        model.ClinicResults = (clinicsResult.Data ?? new())
            .Where(clinic => !clinicId.HasValue || clinic.ClinicId == clinicId.Value)
            .Where(clinic => !areaId.HasValue || clinic.AreaId == areaId.Value)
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
