using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
using MediCare.Application.BackEnd.Dto.DoctorTimeOffDto;
using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.Services;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = nameof(UserRolesEnum.ClinicAdmin))]
public class DoctorTimeOffController : Controller
{
    private readonly IDoctorTimeOffAppService _timeOff;
    private readonly IClinicDoctorAppService _clinicDoctors;
    private readonly IAppointmentEmailService _appointmentEmails;

    public DoctorTimeOffController(
        IDoctorTimeOffAppService timeOff,
        IClinicDoctorAppService clinicDoctors,
        IAppointmentEmailService appointmentEmails)
    {
        _timeOff = timeOff;
        _clinicDoctors = clinicDoctors;
        _appointmentEmails = appointmentEmails;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? page = null, int? pageSize = null)
    {
        var model = await BuildModel(new AdminTimeOffViewModel());

        var paged = Paging.Paginate(model.TimeOff, page, pageSize);
        ViewBag.Pager = paged.Pager;
        model.TimeOff = paged.Items;

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdminTimeOffViewModel form)
    {
        var response = await _timeOff.Create(new CreateDoctorTimeOffRequestDto
        {
            DoctorId = form.DoctorId,
            StartDate = form.StartDate,
            EndDate = form.EndDate,
            Reason = form.Reason
        });

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
        {
            var model = await BuildModel(form);
            model.Error = response.Message;

            return View(nameof(Index), model);
        }

        foreach (var cancelled in response.Data.CancelledAppointments)
            await _appointmentEmails.SendCancellationNoticeAsync(
                cancelled.AppointmentId,
                "The doctor is off on this day.");

        TempData["Success"] = response.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var response = await _timeOff.Delete(id);

        TempData[response.Code == ResultStatusEnum.Success ? "Success" : "Error"] = response.Message;

        return RedirectToAction(nameof(Index));
    }

    private async Task<AdminTimeOffViewModel> BuildModel(AdminTimeOffViewModel model)
    {
        var doctors = await _clinicDoctors.GetClinicDoctors();

        if (doctors.Code == ResultStatusEnum.Success && doctors.Data != null)
        {
            model.Doctors = doctors.Data
                .GroupBy(doctor => doctor.DoctorId)
                .Select(group => group.First())
                .Select(doctor => new AdminTimeOffViewModel.DoctorOption
                {
                    DoctorId = doctor.DoctorId,
                    Name = string.IsNullOrWhiteSpace(doctor.SpecializationName)
                        ? doctor.DoctorName
                        : $"{doctor.DoctorName} · {doctor.SpecializationName}"
                })
                .ToList();
        }

        var timeOff = await _timeOff.GetMyClinicTimeOff();

        if (timeOff.Code == ResultStatusEnum.Success && timeOff.Data != null)
            model.TimeOff = timeOff.Data;
        else
            model.Error ??= timeOff.Message;

        return model;
    }
}
