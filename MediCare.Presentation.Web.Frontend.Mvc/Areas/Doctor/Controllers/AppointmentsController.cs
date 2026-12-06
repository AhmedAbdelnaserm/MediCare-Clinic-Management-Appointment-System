using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Doctor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Doctor.Controllers;

[Area("Doctor")]
[Authorize(Roles = nameof(UserRolesEnum.Doctor))]
public class AppointmentsController : Controller
{
    private static readonly string[] Scopes = { "today", "upcoming", "past", "all" };

    private readonly IAppointmentAppService _appointmentService;

    public AppointmentsController(IAppointmentAppService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    public async Task<IActionResult> Index(string? scope = null, int? statusId = null, string? patient = null, int? page = null, int? pageSize = null)
    {
        var selectedScope = Scopes.Contains(scope) ? scope! : "upcoming";

        var response = await _appointmentService.GetMyDoctorAppointments(selectedScope, statusId);

        var appointments = response.Data ?? new();

        if (!string.IsNullOrWhiteSpace(patient))
            appointments = appointments.Where(item => item.PatientName.Contains(patient.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        var paged = Paging.Paginate(appointments, page, pageSize);
        ViewBag.Pager = paged.Pager;

        var model = new DoctorAppointmentsViewModel
        {
            Scope = selectedScope,
            StatusId = statusId,
            Patient = patient,
            Appointments = paged.Items
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }

    /// <summary>Closes one of the doctor's own visits as completed or a no-show.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id, int statusId, string? scope = null)
    {
        var response = await _appointmentService.CloseMyAppointment(id, statusId);

        TempData[response.Code == ResultStatusEnum.Success ? "Success" : "Error"] = response.Message;

        return RedirectToAction(nameof(Index), new { scope = scope ?? "today" });
    }
}
