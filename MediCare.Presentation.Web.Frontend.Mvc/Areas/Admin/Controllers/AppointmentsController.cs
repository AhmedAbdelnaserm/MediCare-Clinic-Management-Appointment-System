using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.Services;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = nameof(UserRolesEnum.ClinicAdmin))]
public class AppointmentsController : Controller
{
    private readonly IClinicAppointmentAppService _clinicAppointments;
    private readonly IClinicDoctorAppService _clinicDoctors;
    private readonly IAppointmentEmailService _appointmentEmails;

    public AppointmentsController(
        IClinicAppointmentAppService clinicAppointments,
        IClinicDoctorAppService clinicDoctors,
        IAppointmentEmailService appointmentEmails)
    {
        _clinicAppointments = clinicAppointments;
        _clinicDoctors = clinicDoctors;
        _appointmentEmails = appointmentEmails;
    }

    public async Task<IActionResult> Index(string? scope = null, int? statusId = null, string? patient = null, string? doctor = null, int? page = null, int? pageSize = null)
    {
        var response = await _clinicAppointments.GetClinicAppointments(scope, statusId, null);

        var appointments = response.Data ?? new();

        if (!string.IsNullOrWhiteSpace(patient))
            appointments = appointments.Where(item => item.PatientName.Contains(patient.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(doctor))
            appointments = appointments.Where(item => item.DoctorName.Contains(doctor.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        var paged = Paging.Paginate(appointments, page, pageSize);
        ViewBag.Pager = paged.Pager;

        var model = new ClinicAppointmentsViewModel
        {
            Scope = string.IsNullOrWhiteSpace(scope) ? "today" : scope!,
            StatusId = statusId,
            Patient = patient,
            Doctor = doctor,
            Appointments = paged.Items
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Book(string? phone = null, int? doctorId = null, DateTime? date = null)
    {
        var model = new ClinicBookViewModel
        {
            Phone = phone,
            DoctorId = doctorId,
            Date = date ?? DateTime.Today
        };

        await FillBookForm(model);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateWalkInPatient(
        string name, string phone, string? genderId, int? doctorId, DateTime? date)
    {
        var response = await _clinicAppointments.CreateWalkInPatient(new()
        {
            Name = name,
            Phone = phone,
            GenderId = genderId
        });

        if (response.Code == ResultStatusEnum.Success)
        {
            TempData["ClinicNotice"] = "Walk-in patient registered. Pick a slot below to finish the booking.";

            return RedirectToAction(nameof(Book), new { phone, doctorId, date });
        }

        // A duplicate phone is not an error for the desk: the lookup on the
        // Book page finds the existing patient and the booking continues.
        if (response.Message?.Contains("already exists", StringComparison.OrdinalIgnoreCase) == true)
        {
            TempData["ClinicNotice"] = response.Message;

            return RedirectToAction(nameof(Book), new { phone, doctorId, date });
        }

        var model = new ClinicBookViewModel
        {
            Phone = phone,
            DoctorId = doctorId,
            Date = date ?? DateTime.Today,
            WalkInName = name,
            WalkInGenderId = genderId,
            Error = response.Message
        };

        await FillBookForm(model);

        return View(nameof(Book), model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(ClinicBookViewModel form)
    {
        if (form.PatientId <= 0 || form.SlotId <= 0)
        {
            form.Error = "Find the patient by phone and choose a free slot.";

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

        if (response.Data != null)
            await _appointmentEmails.SendBookingConfirmationAsync(response.Data.AppointmentId);

        TempData["ClinicNotice"] = response.Message;

        return RedirectToAction(nameof(Index), new { scope = "upcoming" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason = null)
    {
        var response = await _clinicAppointments.CancelAppointment(id, reason);

        if (response.Code == ResultStatusEnum.Success)
            await _appointmentEmails.SendCancellationNoticeAsync(id, reason);

        TempData["ClinicNotice"] = response.Message;

        return RedirectToAction(nameof(Index), new { scope = "upcoming" });
    }

    /// <summary>Marks a visit at this clinic completed or a no-show.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id, int statusId, string? scope = null)
    {
        var response = await _clinicAppointments.UpdateAppointmentStatus(id, statusId);

        TempData[response.Code == ResultStatusEnum.Success ? "ClinicNotice" : "ClinicError"] = response.Message;

        return RedirectToAction(nameof(Index), new { scope = scope ?? "today" });
    }

    private async Task FillBookForm(ClinicBookViewModel model)
    {
        var doctors = await _clinicDoctors.GetClinicDoctors();
        model.Doctors = doctors.Data ?? new();

        if (!string.IsNullOrWhiteSpace(model.Phone))
        {
            model.PatientSearched = true;

            var found = await _clinicAppointments.FindPatientByPhone(model.Phone);

            if (found.Code != ResultStatusEnum.Success)
            {
                model.Error ??= found.Message;
            }
            else if (found.Data != null)
            {
                model.Patient = found.Data;
                model.PatientId = found.Data.PatientId;
            }
        }

        var slots = await _clinicAppointments.GetBookableSlots(model.DoctorId, model.Date);
        model.Slots = slots.Data ?? new();

        if (model.Slots.Count == 0 && slots.Message?.Contains("off on that day") == true)
            model.Error ??= slots.Message;

        if (model.Error == null && doctors.Code != ResultStatusEnum.Success)
            model.Error = doctors.Message;
    }
}
