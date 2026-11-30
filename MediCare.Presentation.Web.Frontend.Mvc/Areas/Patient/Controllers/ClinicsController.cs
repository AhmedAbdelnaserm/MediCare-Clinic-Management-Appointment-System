using MediCare.Common.Enum;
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

    public async Task<IActionResult> Index(string? q = null, int? areaId = null)
    {
        var response = await _directoryService.SearchClinics(null);

        var everyClinic = (await _directoryService.SearchClinics(null)).Data ?? new();

        ViewBag.Areas = everyClinic
            .Where(clinic => clinic.AreaId > 0 && !string.IsNullOrWhiteSpace(clinic.AreaName))
            .GroupBy(clinic => clinic.AreaId)
            .Select(group => (Id: group.Key, Name: string.IsNullOrWhiteSpace(group.First().CityName)
                ? group.First().AreaName
                : $"{group.First().AreaName} ({group.First().CityName})"))
            .OrderBy(area => area.Name)
            .ToList();
        ViewBag.AreaId = areaId;
        ViewBag.Term = q;
        ViewBag.Error = response.Code == ResultStatusEnum.Success ? null : response.Message;

        var clinics = response.Data ?? new();

        if (areaId.HasValue)
            clinics = clinics.Where(clinic => clinic.AreaId == areaId.Value).ToList();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var nameNeedle = q.Trim();
            clinics = clinics.Where(clinic => (clinic.Name ?? string.Empty).Contains(nameNeedle, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return View(clinics);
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
