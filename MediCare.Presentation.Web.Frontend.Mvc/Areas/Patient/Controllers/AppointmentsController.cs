using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.Services;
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
    private readonly IDoctorDirectoryAppService _directoryService;
    private readonly IAppointmentEmailService _appointmentEmails;

    public AppointmentsController(
        IAppointmentAppService appointmentService,
        IDoctorDirectoryAppService directoryService,
        IAppointmentEmailService appointmentEmails)
    {
        _appointmentService = appointmentService;
        _directoryService = directoryService;
        _appointmentEmails = appointmentEmails;
    }

    public async Task<IActionResult> Index(string? scope = null, int? page = null, int? pageSize = null)
    {
        var selectedScope = Scopes.Contains(scope) ? scope! : "upcoming";

        var response = await _appointmentService.GetMyPatientAppointments(selectedScope);

        var paged = Paging.Paginate(response.Data ?? new(), page, pageSize);
        ViewBag.Pager = paged.Pager;

        var model = new PatientAppointmentsViewModel
        {
            Scope = selectedScope,
            Appointments = paged.Items
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var response = await _appointmentService.GetMyAppointmentDetails(id);

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
        {
            TempData["Error"] = response.Message;
            return RedirectToAction(nameof(Index));
        }

        return View(response.Data);
    }

    [HttpGet]
    public async Task<IActionResult> Book(int doctorId, int? clinicId = null, DateTime? date = null)
    {
        var model = await BuildBookModel(doctorId, clinicId, date);

        if (model == null)
        {
            TempData["Error"] = "This doctor was not found.";
            return RedirectToAction("Index", "Doctors");
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(int doctorId, int slotId, int? clinicId = null, DateTime? date = null)
    {
        var response = await _appointmentService.BookMyAppointment(slotId);

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
        {
            var model = await BuildBookModel(doctorId, clinicId, date);

            if (model == null)
            {
                TempData["Error"] = response.Message;
                return RedirectToAction("Index", "Doctors");
            }

            model.Error = response.Message;
            model.SlotId = slotId;

            return View(model);
        }

        await _appointmentEmails.SendBookingConfirmationAsync(response.Data.AppointmentId);

        TempData["Success"] = "Your appointment was booked.";
        return RedirectToAction(nameof(Details), new { id = response.Data.AppointmentId });
    }

    [HttpGet]
    public async Task<IActionResult> Reschedule(int id, DateTime? date = null)
    {
        var model = await BuildRescheduleModel(id, date);

        if (model == null)
        {
            return RedirectToAction(nameof(Details), new { id });
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reschedule(int id, int slotId, DateTime? date = null)
    {
        var response = await _appointmentService.RescheduleMyAppointment(id, slotId);

        if (response.Code != ResultStatusEnum.Success)
        {
            var model = await BuildRescheduleModel(id, date);

            if (model == null)
            {
                TempData["Error"] = response.Message;
                return RedirectToAction(nameof(Index));
            }

            model.Error = response.Message;
            model.SlotId = slotId;

            return View(model);
        }

        await _appointmentEmails.SendRescheduleNoticeAsync(id);

        TempData["Success"] = "Your appointment was rescheduled.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason = null)
    {
        var response = await _appointmentService.CancelMyAppointment(id, reason);

        if (response.Code != ResultStatusEnum.Success)
        {
            TempData["Error"] = response.Message;
            return RedirectToAction(nameof(Details), new { id });
        }

        await _appointmentEmails.SendCancellationNoticeAsync(id, string.IsNullOrWhiteSpace(reason) ? null : reason.Trim());

        TempData["Success"] = "Your appointment was cancelled.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<PatientBookViewModel?> BuildBookModel(int doctorId, int? clinicId, DateTime? date)
    {
        var doctor = await _directoryService.GetDoctor(doctorId);

        if (doctor.Code != ResultStatusEnum.Success || doctor.Data == null)
            return null;

        var model = new PatientBookViewModel
        {
            DoctorId = doctor.Data.DoctorId,
            DoctorName = doctor.Data.DoctorName,
            SpecializationName = doctor.Data.SpecializationName,
            ConsultationFee = doctor.Data.ConsultationFee,
            Clinics = doctor.Data.ClinicIds
                .Select((id, index) => (id, index < doctor.Data.Clinics.Count ? doctor.Data.Clinics[index] : string.Empty))
                .ToList(),
            ClinicId = clinicId,
            Date = (date ?? DateTime.Today).Date < DateTime.Today ? DateTime.Today : (date ?? DateTime.Today).Date
        };

        if (date.HasValue && date.Value.Date < DateTime.Today)
            model.Info = "That date has already passed. Showing the available times from today instead.";

        if (model.ClinicId.HasValue && model.Clinics.All(clinic => clinic.Id != model.ClinicId.Value))
            model.ClinicId = null;

        var slots = await _appointmentService.GetMyBookableSlots(doctorId, model.ClinicId, model.Date);

        if (slots.Code != ResultStatusEnum.Success)
            model.Error = slots.Message;
        else if ((slots.Data == null || slots.Data.Count == 0)
                 && slots.Message?.Contains("off on that day") == true)
            model.Error = slots.Message;
        else
            model.Slots = slots.Data ?? new();

        return model;
    }

    private async Task<PatientRescheduleViewModel?> BuildRescheduleModel(int appointmentId, DateTime? date)
    {
        var details = await _appointmentService.GetMyAppointmentDetails(appointmentId);

        if (details.Code != ResultStatusEnum.Success || details.Data == null)
        {
            TempData["Error"] = details.Message;
            return null;
        }

        if (!details.Data.CanReschedule)
        {
            TempData["Error"] = "This appointment can no longer be rescheduled.";
            return null;
        }

        var appointment = details.Data;

        var model = new PatientRescheduleViewModel
        {
            AppointmentId = appointment.AppointmentId,
            DoctorId = appointment.DoctorId,
            DoctorName = appointment.DoctorName,
            SpecializationName = appointment.SpecializationName,
            ClinicName = appointment.ClinicName,
            CurrentStartAt = appointment.StartAt,
            Date = (date ?? DateTime.Today).Date < DateTime.Today ? DateTime.Today : (date ?? DateTime.Today).Date
        };

        if (date.HasValue && date.Value.Date < DateTime.Today)
            model.Info = "That date has already passed. Showing the available times from today instead.";

        var slots = await _appointmentService.GetMyBookableSlots(appointment.DoctorId, null, model.Date);

        if (slots.Code != ResultStatusEnum.Success)
            model.Error = slots.Message;
        else if ((slots.Data == null || slots.Data.Count == 0)
                 && slots.Message?.Contains("off on that day") == true)
            model.Error = slots.Message;
        else
            model.Slots = slots.Data ?? new();

        return model;
    }
}
