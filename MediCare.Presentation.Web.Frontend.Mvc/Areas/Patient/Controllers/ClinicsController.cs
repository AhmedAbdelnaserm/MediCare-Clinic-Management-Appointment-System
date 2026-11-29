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

    public async Task<IActionResult> Index(string? q = null)
    {
        var response = await _directoryService.SearchClinics(q);

        ViewBag.Term = q;
        ViewBag.Error = response.Code == ResultStatusEnum.Success ? null : response.Message;

        return View(response.Data ?? new());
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
