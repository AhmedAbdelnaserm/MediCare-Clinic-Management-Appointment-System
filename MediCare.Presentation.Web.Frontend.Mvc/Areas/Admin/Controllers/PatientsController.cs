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

    public async Task<IActionResult> Index(string? term = null)
    {
        var response = await _clinicAppointments.GetClinicPatients(term);

        var model = new ClinicPatientsViewModel
        {
            Term = term,
            Patients = response.Data ?? new()
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }
}
