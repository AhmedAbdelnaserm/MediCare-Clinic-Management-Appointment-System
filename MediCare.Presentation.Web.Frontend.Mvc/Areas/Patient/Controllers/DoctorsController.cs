using MediCare.Common.Enum;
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

    public DoctorsController(IDoctorDirectoryAppService directoryService)
    {
        _directoryService = directoryService;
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

        if (!string.IsNullOrWhiteSpace(q) || clinicId.HasValue)
        {
            var clinicsResult = await _directoryService.SearchClinics(q);
            model.ClinicResults = (clinicsResult.Data ?? new())
                .Where(clinic => !clinicId.HasValue || clinic.ClinicId == clinicId.Value)
                .ToList();
        }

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
