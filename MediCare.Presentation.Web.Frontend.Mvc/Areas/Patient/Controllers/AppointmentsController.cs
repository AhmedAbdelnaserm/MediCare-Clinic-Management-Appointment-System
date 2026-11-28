using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Patient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Patient.Controllers;

[Area("Patient")]
[Authorize(Roles = nameof(UserRolesEnum.Patient))]
public class AppointmentsController : Controller
{
    private static readonly string[] Scopes = { "today", "upcoming", "past", "all" };

    private readonly IAppointmentAppService _appointmentService;

    public AppointmentsController(IAppointmentAppService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    public async Task<IActionResult> Index(string? scope = null)
    {
        var selectedScope = Scopes.Contains(scope) ? scope! : "upcoming";

        var response = await _appointmentService.GetMyPatientAppointments(selectedScope);

        var model = new PatientAppointmentsViewModel
        {
            Scope = selectedScope,
            Appointments = response.Data ?? new()
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }
}
