using MediCare.Common.Enum;
using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Patient.Controllers;

[Area("Patient")]
[Authorize(Roles = nameof(UserRolesEnum.Patient))]
public class ClinicsController : Controller
{
    private readonly IDoctorDirectoryAppService _directoryService;

    public ClinicsController(IDoctorDirectoryAppService directoryService)
    {
        _directoryService = directoryService;
    }

    public async Task<IActionResult> Index(string? q = null, int? cityId = null, int? areaId = null, int? page = null, int? pageSize = null)
    {
        var response = await _directoryService.SearchClinics(null);

        var areaOptions = (await _directoryService.GetAreaOptions()).Data ?? new();

        // An area on its own (an old link) brings its city along, so the two filters never disagree.
        if (areaId.HasValue)
        {
            var chosen = areaOptions.FirstOrDefault(area => area.Id == areaId.Value);

            if (chosen == null)
                areaId = null;
            else
                cityId = chosen.CityId;
        }

        ViewBag.Cities = (await _directoryService.GetCityOptions()).Data ?? new();
        ViewBag.Areas = areaOptions;
        ViewBag.CityId = cityId;
        ViewBag.AreaId = areaId;
        ViewBag.Term = q;
        ViewBag.Error = response.Code == ResultStatusEnum.Success ? null : response.Message;

        var clinics = response.Data ?? new();

        if (cityId.HasValue)
            clinics = clinics.Where(clinic => clinic.CityId == cityId.Value).ToList();

        if (areaId.HasValue)
            clinics = clinics.Where(clinic => clinic.AreaId == areaId.Value).ToList();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var nameNeedle = q.Trim();
            clinics = clinics.Where(clinic => (clinic.Name ?? string.Empty).Contains(nameNeedle, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var paged = Paging.Paginate(clinics, page, pageSize);
        ViewBag.Pager = paged.Pager;

        return View(paged.Items);
    }

    public async Task<IActionResult> Details(int id)
    {
        var response = await _directoryService.GetClinic(id);

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
        {
            TempData["Error"] = response.Message;
            return RedirectToAction(nameof(Index));
        }

        return View(response.Data);
    }
}
