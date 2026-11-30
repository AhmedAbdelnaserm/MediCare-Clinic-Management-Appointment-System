using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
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

    public async Task<IActionResult> Index(string? name, string? specialization, string? clinic, string? email, int? page = null, int? pageSize = null)
    {
        var result = await _directory.GetDoctors(null);

        var all = result.Doctors;
        var doctors = all;

        if (!string.IsNullOrWhiteSpace(name))
            doctors = doctors.Where(d => d.Name.Contains(name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(specialization))
            doctors = doctors.Where(d => string.Equals(d.SpecializationName, specialization.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(clinic))
            doctors = doctors.Where(d => d.ClinicNames.Any(c => string.Equals(c, clinic.Trim(), StringComparison.OrdinalIgnoreCase))).ToList();

        if (!string.IsNullOrWhiteSpace(email))
            doctors = doctors.Where(d => d.Email.Contains(email.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        var paged = Paging.Paginate(doctors, page, pageSize);
        ViewBag.Pager = paged.Pager;

        return View(new SuperAdminDoctorsIndexViewModel
        {
            Name = name,
            Specialization = specialization,
            Clinic = clinic,
            Email = email,
            SpecializationOptions = all.Select(d => d.SpecializationName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().OrderBy(n => n).ToList(),
            ClinicOptions = all.SelectMany(d => d.ClinicNames).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().OrderBy(n => n).ToList(),
            Doctors = paged.Items,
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

    public async Task<IActionResult> Index(string? name, string? email, string? phone, int? page = null, int? pageSize = null)
    {
        var result = await _directory.GetPatients(null);

        var patients = result.Patients;

        if (!string.IsNullOrWhiteSpace(name))
            patients = patients.Where(p => p.Name.Contains(name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(email))
            patients = patients.Where(p => p.Email.Contains(email.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(phone))
            patients = patients.Where(p => p.Phone.Contains(phone.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        var paged = Paging.Paginate(patients, page, pageSize);
        ViewBag.Pager = paged.Pager;

        return View(new SuperAdminPatientsIndexViewModel
        {
            Name = name,
            Email = email,
            Phone = phone,
            Patients = paged.Items,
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

    public async Task<IActionResult> Index(string scope = "upcoming", string? patient = null, string? doctor = null, string? clinic = null, int? page = null, int? pageSize = null)
    {
        scope = scope is "today" or "past" or "all" ? scope : "upcoming";
        var result = await _directory.GetAppointments(scope, null, null);

        var all = result.Appointments;
        var appointments = all;

        if (!string.IsNullOrWhiteSpace(patient))
            appointments = appointments.Where(a => a.PatientName.Contains(patient.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(doctor))
            appointments = appointments.Where(a => a.DoctorName.Contains(doctor.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(clinic))
            appointments = appointments.Where(a => string.Equals(a.ClinicName, clinic.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        var paged = Paging.Paginate(appointments, page, pageSize);
        ViewBag.Pager = paged.Pager;

        return View(new SuperAdminAppointmentsIndexViewModel
        {
            Scope = scope,
            Patient = patient,
            Doctor = doctor,
            Clinic = clinic,
            ClinicOptions = all.Select(a => a.ClinicName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().OrderBy(n => n).ToList(),
            Appointments = paged.Items,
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
