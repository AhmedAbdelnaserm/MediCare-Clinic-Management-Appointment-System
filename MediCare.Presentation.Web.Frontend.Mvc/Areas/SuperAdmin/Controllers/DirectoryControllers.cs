using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Common.Enum;
using MediCare.Presentation.Web.Frontend.Mvc.Areas.SuperAdmin.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.SuperAdmin.Controllers;

[Area("SuperAdmin")]
[Authorize(Roles = nameof(UserRolesEnum.SuperAdmin))]
public class DoctorsController : Controller
{
    private readonly ISuperAdminDirectoryAppService _directory;

    public DoctorsController(ISuperAdminDirectoryAppService directory)
    {
        _directory = directory;
    }

    public async Task<IActionResult> Index(string? term)
    {
        var result = await _directory.GetDoctors(term);

        return View(new SuperAdminDoctorsIndexViewModel
        {
            Term = term,
            Doctors = result.Doctors,
            Error = result.Success ? null : result.Error
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var result = await _directory.GetDoctor(id);
        if (!result.Success || result.Doctor is null)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        return View(result.Doctor);
    }
}

[Area("SuperAdmin")]
[Authorize(Roles = nameof(UserRolesEnum.SuperAdmin))]
public class PatientsController : Controller
{
    private readonly ISuperAdminDirectoryAppService _directory;

    public PatientsController(ISuperAdminDirectoryAppService directory)
    {
        _directory = directory;
    }

    public async Task<IActionResult> Index(string? term)
    {
        var result = await _directory.GetPatients(term);

        return View(new SuperAdminPatientsIndexViewModel
        {
            Term = term,
            Patients = result.Patients,
            Error = result.Success ? null : result.Error
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var result = await _directory.GetPatient(id);
        if (!result.Success || result.Patient is null)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        return View(result.Patient);
    }
}

[Area("SuperAdmin")]
[Authorize(Roles = nameof(UserRolesEnum.SuperAdmin))]
public class AppointmentsController : Controller
{
    private readonly ISuperAdminDirectoryAppService _directory;

    public AppointmentsController(ISuperAdminDirectoryAppService directory)
    {
        _directory = directory;
    }

    public async Task<IActionResult> Index(string scope = "upcoming", string? term = null)
    {
        scope = scope is "today" or "past" or "all" ? scope : "upcoming";
        var result = await _directory.GetAppointments(scope, term, null);

        return View(new SuperAdminAppointmentsIndexViewModel
        {
            Scope = scope,
            Term = term,
            Appointments = result.Appointments,
            Error = result.Success ? null : result.Error
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var result = await _directory.GetAppointment(id);
        if (!result.Success || result.Appointment is null)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        return View(result.Appointment);
    }
}
