using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = nameof(UserRolesEnum.ClinicAdmin))]
public class AppointmentsController : Controller
{
    private readonly IClinicAppointmentAppService _clinicAppointments;

    public AppointmentsController(IClinicAppointmentAppService clinicAppointments)
    {
        _clinicAppointments = clinicAppointments;
    }

    public async Task<IActionResult> Index(string? scope = null, int? statusId = null, string? term = null)
    {
        var response = await _clinicAppointments.GetClinicAppointments(scope, statusId, term);

        var model = new ClinicAppointmentsViewModel
        {
            Scope = string.IsNullOrWhiteSpace(scope) ? "today" : scope!,
            StatusId = statusId,
            Term = term,
            Appointments = response.Data ?? new()
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Book(int? patientId = null, DateTime? date = null)
    {
        var model = new ClinicBookViewModel
        {
            PatientId = patientId ?? 0,
            Date = date ?? DateTime.Today
        };

        await FillBookForm(model);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(ClinicBookViewModel form)
    {
        if (form.PatientId <= 0 || form.SlotId <= 0)
        {
            form.Error = "Choose a patient and a free slot.";

            await FillBookForm(form);

            return View(form);
        }

        var response = await _clinicAppointments.BookAppointment(new()
        {
            PatientId = form.PatientId,
            SlotId = form.SlotId
        });

        if (response.Code != ResultStatusEnum.Success)
        {
            form.Error = response.Message;

            await FillBookForm(form);

            return View(form);
        }

        TempData["ClinicNotice"] = response.Message;

        return RedirectToAction(nameof(Index), new { scope = "upcoming" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason = null)
    {
        var response = await _clinicAppointments.CancelAppointment(id, reason);

        TempData["ClinicNotice"] = response.Message;

        return RedirectToAction(nameof(Index), new { scope = "upcoming" });
    }

    private async Task FillBookForm(ClinicBookViewModel model)
    {
        var patients = await _clinicAppointments.GetClinicPatients();
        var slots = await _clinicAppointments.GetBookableSlots(null, model.Date);

        model.Patients = patients.Data ?? new();
        model.Slots = slots.Data ?? new();

        if (model.Error == null)
        {
            model.Error = patients.Code == ResultStatusEnum.Success ? null : patients.Message;
        }
    }
}
