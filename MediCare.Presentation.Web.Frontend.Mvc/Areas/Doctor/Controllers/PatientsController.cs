using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
using MediCare.Application.BackEnd.Dto.MedicalRecordDto;
using MediCare.Common.Enum;
using MediCare.Common.Interface;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Doctor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Doctor.Controllers;

[Area("Doctor")]
[Authorize(Roles = nameof(UserRolesEnum.Doctor))]
public class PatientsController : Controller
{
    private readonly IAppointmentAppService _appointmentService;
    private readonly IMedicalRecordAppService _medicalRecordService;
    private readonly IFileStorageService _fileStorage;

    public PatientsController(
        IAppointmentAppService appointmentService,
        IMedicalRecordAppService medicalRecordService,
        IFileStorageService fileStorage)
    {
        _appointmentService = appointmentService;
        _medicalRecordService = medicalRecordService;
        _fileStorage = fileStorage;
    }

    public async Task<IActionResult> Index(string? term = null, int? page = null, int? pageSize = null)
    {
        var response = await _appointmentService.GetMyDoctorPatients(term);

        var paged = Paging.Paginate(response.Data ?? new(), page, pageSize);
        ViewBag.Pager = paged.Pager;

        var model = new DoctorPatientsViewModel
        {
            Term = term,
            Patients = paged.Items
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        if (id <= default(int))
            return NotFound();

        var patientsResponse = await _appointmentService.GetMyDoctorPatients();
        var patient = patientsResponse.Data?.FirstOrDefault(item => item.PatientId == id);

        if (patient == null)
            return NotFound();

        var recordsResponse = await _medicalRecordService.GetPatientRecords(id);
        var appointmentsResponse = await _appointmentService.GetMyDoctorAppointments("all");

        var model = new DoctorPatientFileViewModel
        {
            Patient = patient,
            Records = recordsResponse.Data ?? new(),
            Appointments = (appointmentsResponse.Data ?? new())
                .Where(appointment => appointment.PatientId == id)
                .ToList()
        };

        if (recordsResponse.Code != ResultStatusEnum.Success)
            model.Error = recordsResponse.Message;

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Record(int? appointmentId = null)
    {
        var model = await BuildRecordForm(appointmentId);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Record(DoctorRecordFormViewModel form)
    {
        if (form.AppointmentId <= default(int))
        {
            form.Error = "Choose the visit this record belongs to.";
            await RefillVisits(form);

            return View(form);
        }

        var request = new CreateMedicalRecordRequestDto
        {
            AppointmentId = form.AppointmentId,
            Symptoms = form.Symptoms,
            Diagnosis = form.Diagnosis,
            TreatmentNotes = form.TreatmentNotes,
            PrescriptionInstructions = form.PrescriptionInstructions,
            PrescriptionItems = (form.PrescriptionItems ?? new())
                .Where(item => !string.IsNullOrWhiteSpace(item.MedicationName))
                .Select(item => new PrescriptionItemRequestDto
                {
                    MedicationName = item.MedicationName,
                    Dosage = item.Dosage,
                    Frequency = item.Frequency,
                    Duration = item.Duration,
                    Instructions = item.Instructions
                })
                .ToList(),
            Attachments = (form.Files ?? new())
                .Where(file => file.Length > 0)
                .Select(file => new AttachmentUploadDto
                {
                    FileName = file.FileName,
                    ContentType = file.ContentType,
                    Length = file.Length,
                    Content = file.OpenReadStream(),
                    AttachmentTypeId = form.AttachmentTypeId
                })
                .ToList()
        };

        var response = await _medicalRecordService.CreateRecord(request);

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
        {
            form.Error = response.Message;
            await RefillVisits(form);

            return View(form);
        }

        TempData["RecordSaved"] = "The medical record was saved and is now visible to the patient.";

        return RedirectToAction(nameof(Details), new { id = response.Data.PatientId });
    }

    /// <summary>Edit a record. The old version is kept, not overwritten.</summary>
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var response = await _medicalRecordService.GetMyDoctorRecord(id);

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
        {
            TempData["RecordError"] = response.Message;

            return RedirectToAction(nameof(Index));
        }

        var record = response.Data;

        if (!record.IsCurrent)
        {
            TempData["RecordError"] = "Only the latest version of a record can be edited.";

            return RedirectToAction(nameof(History), new { id });
        }

        var model = new DoctorRecordFormViewModel
        {
            RecordId = record.MedicalRecordId,
            AppointmentId = record.AppointmentId,
            PatientName = record.PatientName,
            VisitAt = record.VisitAt,
            Symptoms = record.Symptoms,
            Diagnosis = record.Diagnosis,
            TreatmentNotes = record.TreatmentNotes,
            PrescriptionInstructions = record.PrescriptionInstructions,
            PrescriptionItems = record.PrescriptionItems
                .Select(item => new PrescriptionRowViewModel
                {
                    MedicationName = item.MedicationName,
                    Dosage = item.Dosage,
                    Frequency = item.Frequency,
                    Duration = item.Duration,
                    Instructions = item.Instructions
                })
                .ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(DoctorRecordFormViewModel form)
    {
        if (form.RecordId <= default(int))
        {
            TempData["RecordError"] = "This record was not found.";

            return RedirectToAction(nameof(Index));
        }

        var request = new CreateMedicalRecordRequestDto
        {
            Symptoms = form.Symptoms,
            Diagnosis = form.Diagnosis,
            TreatmentNotes = form.TreatmentNotes,
            PrescriptionInstructions = form.PrescriptionInstructions,
            PrescriptionItems = (form.PrescriptionItems ?? new())
                .Where(item => !string.IsNullOrWhiteSpace(item.MedicationName))
                .Select(item => new PrescriptionItemRequestDto
                {
                    MedicationName = item.MedicationName,
                    Dosage = item.Dosage,
                    Frequency = item.Frequency,
                    Duration = item.Duration,
                    Instructions = item.Instructions
                })
                .ToList(),
            Attachments = (form.Files ?? new())
                .Where(file => file.Length > 0)
                .Select(file => new AttachmentUploadDto
                {
                    FileName = file.FileName,
                    ContentType = file.ContentType,
                    Length = file.Length,
                    Content = file.OpenReadStream(),
                    AttachmentTypeId = form.AttachmentTypeId
                })
                .ToList()
        };

        var response = await _medicalRecordService.ReviseRecord(form.RecordId, request);

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
        {
            form.Error = response.Message;

            return View(form);
        }

        TempData["RecordSaved"] = "The record was updated. The previous version is kept in the history.";

        return RedirectToAction(nameof(Details), new { id = response.Data.PatientId });
    }

    /// <summary>Every version of one record, newest first. Old versions stay readable.</summary>
    [HttpGet]
    // id here is a medical RECORD id (not a patient id), like Edit.
    public async Task<IActionResult> History(int id)
    {
        var response = await _medicalRecordService.GetRecordHistory(id);

        // A record that does not exist, or is not this doctor's, is a plain 404.
        if (response.Code != ResultStatusEnum.Success
            || response.Data == null
            || response.Data.Count == 0)
            return NotFound();

        return View(new DoctorRecordHistoryViewModel
        {
            Versions = response.Data
        });
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id, bool inline = false)
    {
        var response = await _medicalRecordService.GetAttachment(id);

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
            return NotFound();

        var stream = _fileStorage.OpenRead(response.Data.StorageKey);

        return FileDelivery.Send(this, stream, response.Data.ContentType, response.Data.FileName, inline);
    }

    private async Task<DoctorRecordFormViewModel> BuildRecordForm(int? appointmentId)
    {
        var appointmentsResponse = await _appointmentService.GetMyDoctorAppointments("all");

        var visits = (appointmentsResponse.Data ?? new())
            .Where(appointment => appointment.AppointmentStatusId != (int)AppointmentStatus.Cancelled
                                  && appointment.AppointmentStatusId != (int)AppointmentStatus.NoShow)
            .OrderByDescending(appointment => appointment.StartAt)
            .ToList();

        var selected = appointmentId.HasValue
            ? visits.FirstOrDefault(appointment => appointment.AppointmentId == appointmentId.Value)
            : null;

        return new DoctorRecordFormViewModel
        {
            AppointmentId = selected?.AppointmentId ?? 0,
            PatientName = selected?.PatientName,
            VisitAt = selected?.StartAt ?? default,
            AvailableVisits = visits
        };
    }

    private async Task RefillVisits(DoctorRecordFormViewModel form)
    {
        var appointmentsResponse = await _appointmentService.GetMyDoctorAppointments("all");

        form.AvailableVisits = (appointmentsResponse.Data ?? new())
            .Where(appointment => appointment.AppointmentStatusId != (int)AppointmentStatus.Cancelled
                                  && appointment.AppointmentStatusId != (int)AppointmentStatus.NoShow)
            .OrderByDescending(appointment => appointment.StartAt)
            .ToList();
    }
}
