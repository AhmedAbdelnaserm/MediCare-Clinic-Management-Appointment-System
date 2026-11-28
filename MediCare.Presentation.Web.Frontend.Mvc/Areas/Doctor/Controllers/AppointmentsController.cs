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

    public async Task<IActionResult> Index(string? scope = null, int? statusId = null)
    {
        var selectedScope = Scopes.Contains(scope) ? scope! : "upcoming";

        var response = await _appointmentService.GetMyDoctorAppointments(selectedScope, statusId);

        var model = new DoctorAppointmentsViewModel
        {
            Scope = selectedScope,
            StatusId = statusId,
            Appointments = response.Data ?? new()
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }
}
