using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
using MediCare.Application.BackEnd.Dto.ClinicAppointmentDto;
using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = nameof(UserRolesEnum.ClinicAdmin))]
public class PatientsController : Controller
{
    private readonly IClinicAppointmentAppService _clinicAppointments;

    public PatientsController(IClinicAppointmentAppService clinicAppointments)
    {
        _clinicAppointments = clinicAppointments;
    }

    public async Task<IActionResult> Index(string? name = null, string? phone = null, int? page = null, int? pageSize = null)
    {
        var response = await _clinicAppointments.GetClinicPatients(null);

        var patients = response.Data ?? new();

        if (!string.IsNullOrWhiteSpace(name))
            patients = patients.Where(patient => patient.PatientName.Contains(name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(phone))
            patients = patients.Where(patient => (patient.PhoneNumber ?? string.Empty).Contains(phone.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        var paged = Paging.Paginate(patients, page, pageSize);
        ViewBag.Pager = paged.Pager;

        var model = new ClinicPatientsViewModel
        {
            Name = name,
            Phone = phone,
            Patients = paged.Items
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new WalkInPatientViewModel());
    }

    /// <summary>Registers a walk-in patient (name + phone, no account), then offers to book for them.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(WalkInPatientViewModel form)
    {
        var response = await _clinicAppointments.CreateWalkInPatient(new CreateWalkInPatientDto
        {
            Name = form.Name,
            Phone = form.Phone,
            GenderId = form.GenderId
        });

        if (response.Code != ResultStatusEnum.Success)
        {
            form.Error = response.Message;
            return View(form);
        }

        var phone = new string((form.Phone ?? string.Empty).Where(char.IsDigit).ToArray());

        TempData["ClinicNotice"] = $"{response.Data?.PatientName ?? "The patient"} was registered. Pick a doctor and a free slot to book their visit.";

        return RedirectToAction("Book", "Appointments", new { area = "Admin", phone });
    }
}
