using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.AppointmentDto;
using MediCare.Application.BackEnd.Dto.MedicalRecordDto;
using MediCare.Application.BackEnd.Localization;
using MediCare.Common.Dto;
using MediCare.Common.Enum;
using MediCare.Common.Interface;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IUnitOfWork;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.Extensions.Logging;

namespace MediCare.Application.BackEnd.AppService;

public class MedicalRecordAppService : BaseAppService, IMedicalRecordAppService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    private const long MaxAttachmentBytes = 10 * 1024 * 1024;

    private const int MaxAttachmentsPerRecord = 10;

    /// <summary>Only these file kinds are accepted. The content type is taken from
    /// this table, never from what the browser claims, so a renamed executable
    /// cannot be served back as an image.</summary>
    private static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".txt"] = "text/plain"
    };

    private readonly IFileStorageService _fileStorage;

    private readonly INotificationPublisher _notifications;

    public MedicalRecordAppService(
        IMapper mapper,
        ILocalizationService localization,
        ILogger<MedicalRecordAppService> logger,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IFileStorageService fileStorage,
        INotificationPublisher notifications)
        : base(mapper, localization, logger, unitOfWork, currentUser)
    {
        _fileStorage = fileStorage;
        _notifications = notifications;
    }

    public async Task<ResponseDto<List<MedicalRecordDto>>> GetPatientRecords(int patientId)
    {
        var response = new ResponseDto<List<MedicalRecordDto>>();

        if (patientId <= default(int))
            return response.GetErrorResponse(Localization.InvalidData);

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var appointments = await UnitOfWork.AppointmentRepository.GetByDoctorId(doctor.DoctorId);

        if (appointments.All(appointment => appointment.PatientId != patientId))
            return response.GetErrorResponse("This patient has no appointment with you.");

        // A doctor reads only the records written under their own name.
        var records = await UnitOfWork.MedicalRecordRepository.GetByPatientAndDoctor(patientId, doctor.DoctorId);

        return response.GetSuccessResponse(await MapList(records), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<MedicalRecordDto>>> GetMyDoctorRecords(string? term = null)
    {
        var response = new ResponseDto<List<MedicalRecordDto>>();

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var records = await UnitOfWork.MedicalRecordRepository.GetWhereAsync(
            record => record.DoctorId == doctor.DoctorId && record.DeleteStatusId == NotDeleted,
            "Doctor.User,Doctor.Specialization,Patient.User,Appointment.Slot.ClinicDoctor.Clinic,Prescriptions");

        var list = await MapList(records);

        var normalized = string.IsNullOrWhiteSpace(term) ? null : term.Trim().ToLowerInvariant();

        if (normalized != null)
        {
            list = list
                .Where(record => record.PatientName.ToLowerInvariant().Contains(normalized)
                                 || record.Diagnosis.ToLowerInvariant().Contains(normalized))
                .ToList();
        }

        return response.GetSuccessResponse(list, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<MedicalRecordDto>>> GetMyPatientRecords()
    {
        var response = new ResponseDto<List<MedicalRecordDto>>();

        var userId = CurrentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId))
            return response.GetErrorResponse(Localization.InvalidData);

        var patient = await UnitOfWork.PatientRepository.GetByUserId(userId);

        if (patient == null)
            return response.GetErrorResponse("Patient profile was not found for the current user.");

        var records = await UnitOfWork.MedicalRecordRepository.GetByPatientId(patient.PatientId);

        return response.GetSuccessResponse(await MapList(records), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<MedicalRecordDto>> CreateRecord(CreateMedicalRecordRequestDto request)
    {
        var response = new ResponseDto<MedicalRecordDto>();

        if (request == null || request.AppointmentId <= default(int) || string.IsNullOrWhiteSpace(request.Diagnosis))
            return response.GetErrorResponse("A visit and a diagnosis are required.");

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var appointment = await UnitOfWork.AppointmentRepository.GetAppointment(request.AppointmentId);

        // The visit has to belong to this doctor: the id comes from the form, so it
        // cannot be trusted to point at someone else's patient.
        if (appointment == null || appointment.Slot?.ClinicDoctor?.DoctorId != doctor.DoctorId)
            return response.GetErrorResponse("This visit is not one of your appointments.");

        var alreadyWritten = await UnitOfWork.MedicalRecordRepository.GetAnyAsync(
            record => record.AppointmentId == appointment.AppointmentId && record.DeleteStatusId == NotDeleted);

        if (alreadyWritten)
            return response.GetErrorResponse("This visit already has a medical record.");

        var files = request.Attachments?.Where(file => file.Content != null && file.Length > 0).ToList() ?? new();

        if (files.Count > MaxAttachmentsPerRecord)
            return response.GetErrorResponse($"You can attach up to {MaxAttachmentsPerRecord} files to one record.");

        foreach (var file in files)
        {
            if (file.Length > MaxAttachmentBytes)
                return response.GetErrorResponse($"\"{file.FileName}\" is larger than 10 MB.");

            if (!AllowedExtensions.ContainsKey(Path.GetExtension(file.FileName)))
                return response.GetErrorResponse($"\"{file.FileName}\" is not an accepted file type. Use PDF, image, Word or text.");
        }

        var userId = CurrentUser.UserId;

        var record = new MedicalRecord
        {
            AppointmentId = appointment.AppointmentId,
            PatientId = appointment.PatientId,
            DoctorId = doctor.DoctorId,
            Symptoms = request.Symptoms?.Trim(),
            Diagnosis = request.Diagnosis.Trim(),
            TreatmentNotes = request.TreatmentNotes?.Trim(),
            CreationTime = DateTime.UtcNow,
            CreatorUserId = userId,
            DeleteStatusId = NotDeleted
        };

        var items = (request.PrescriptionItems ?? new())
            .Where(item => !string.IsNullOrWhiteSpace(item.MedicationName))
            .ToList();

        if (items.Count > 0 || !string.IsNullOrWhiteSpace(request.PrescriptionInstructions))
        {
            record.Prescriptions.Add(new Prescription
            {
                GeneralInstructions = request.PrescriptionInstructions?.Trim(),
                CreationTime = DateTime.UtcNow,
                CreatorUserId = userId,
                DeleteStatusId = NotDeleted,
                Items = items.Select(item => new PrescriptionItem
                {
                    MedicationName = item.MedicationName.Trim(),
                    Dosage = item.Dosage?.Trim(),
                    Frequency = item.Frequency?.Trim(),
                    Duration = item.Duration?.Trim(),
                    Instructions = item.Instructions?.Trim(),
                    CreationTime = DateTime.UtcNow,
                    CreatorUserId = userId,
                    DeleteStatusId = NotDeleted
                }).ToList()
            });
        }

        try
        {
            await UnitOfWork.MedicalRecordRepository.CreateAsync(record);

            await UnitOfWork.Commit();

            // Tell the patient their record is ready, in the same save as the record.
            await _notifications.PublishAsync(
                appointment.Patient?.UserId,
                "New medical record",
                $"{record.Diagnosis} · {record.Doctor?.User?.FullName ?? "your doctor"}",
                "/Patient/Records",
                "file-text",
                "violet",
                "record");

            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Creating a medical record for appointment {AppointmentId} failed", appointment.AppointmentId);

            return response.GetErrorResponse("The record could not be saved. Please try again.");
        }

        var attachments = await SaveAttachments(record, files, userId);

        record.Appointment = appointment;

        var dto = MapToDto(record, attachments);

        return response.GetSuccessResponse(dto, "The record was saved.");
    }

    public async Task<ResponseDto<AttachmentDownloadDto>> GetAttachment(int uploadedAttachmentId)
    {
        var response = new ResponseDto<AttachmentDownloadDto>();

        if (uploadedAttachmentId <= default(int))
            return response.GetErrorResponse(Localization.InvalidData);

        var userId = CurrentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId))
            return response.GetErrorResponse(Localization.InvalidData);

        var attachment = await UnitOfWork.UploadedAttachmentRepository.GetAttachment(uploadedAttachmentId);

        if (attachment?.MedicalRecord == null)
            return response.GetErrorResponse("This file was not found.");

        var record = attachment.MedicalRecord;

        var isOwnDoctor = (await UnitOfWork.DoctorRepository.GetWhereAsync(
            doctor => doctor.UserId == userId && doctor.DoctorId == record.DoctorId && doctor.DeleteStatusId == NotDeleted)).Count > 0;

        if (!isOwnDoctor)
        {
            var patient = await UnitOfWork.PatientRepository.GetByUserId(userId);

            var isOwnPatient = patient != null && patient.PatientId == record.PatientId;

            if (!isOwnPatient)
                return response.GetErrorResponse("You do not have access to this file.");
        }

        if (!_fileStorage.Exists(attachment.FilePath))
        {
            Logger.LogWarning("Attachment {AttachmentId} is missing from storage", attachment.UploadedAttachmentId);

            return response.GetErrorResponse("This file is no longer available.");
        }

        var contentType = AllowedExtensions.TryGetValue(Path.GetExtension(attachment.FileName), out var known)
            ? known
            : "application/octet-stream";

        return response.GetSuccessResponse(new AttachmentDownloadDto
        {
            StorageKey = attachment.FilePath,
            FileName = attachment.FileName,
            ContentType = contentType
        }, Localization.GeneralSuccess);
    }

    private async Task<List<UploadedAttachment>> SaveAttachments(
        MedicalRecord record,
        List<AttachmentUploadDto> files,
        string? userId)
    {
        var saved = new List<UploadedAttachment>();

        if (files.Count == 0)
            return saved;

        var storedKeys = new List<string>();

        try
        {
            foreach (var file in files)
            {
                var extension = Path.GetExtension(file.FileName);

                var storageKey = await _fileStorage.SaveAsync(file.Content!, file.FileName);

                storedKeys.Add(storageKey);

                var attachment = new UploadedAttachment
                {
                    MedicalRecordId = record.MedicalRecordId,
                    FileName = Path.GetFileName(file.FileName),
                    FilePath = storageKey,
                    ContentType = AllowedExtensions[extension],
                    FileSize = file.Length,
                    AttachmentTypeId = file.AttachmentTypeId <= default(int)
                        ? (int)AttachmentType.ConsultationReport
                        : file.AttachmentTypeId,
                    CreationTime = DateTime.UtcNow,
                    CreatorUserId = userId,
                    DeleteStatusId = NotDeleted
                };

                await UnitOfWork.UploadedAttachmentRepository.CreateAsync(attachment);

                saved.Add(attachment);
            }

            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Saving attachments for record {RecordId} failed", record.MedicalRecordId);

            // The rows were not saved, so the files must not stay behind either.
            foreach (var key in storedKeys)
            {
                try
                {
                    _fileStorage.Delete(key);
                }
                catch (Exception cleanupException)
                {
                    Logger.LogWarning(cleanupException, "Cleaning up stored file {StorageKey} failed", key);
                }
            }

            return new List<UploadedAttachment>();
        }

        return saved;
    }

    private async Task<List<MedicalRecordDto>> MapList(List<MedicalRecord> records)
    {
        if (records.Count == 0)
            return new List<MedicalRecordDto>();

        var recordIds = records.Select(record => record.MedicalRecordId).ToList();

        var attachments = await UnitOfWork.UploadedAttachmentRepository.GetWhereAsync(
            attachment => recordIds.Contains(attachment.MedicalRecordId) && attachment.DeleteStatusId == NotDeleted);

        var byRecord = attachments
            .GroupBy(attachment => attachment.MedicalRecordId)
            .ToDictionary(group => group.Key, group => group.OrderBy(attachment => attachment.UploadedAttachmentId).ToList());

        return records
            .Select(record => MapToDto(
                record,
                byRecord.TryGetValue(record.MedicalRecordId, out var list) ? list : new List<UploadedAttachment>()))
            .OrderByDescending(record => record.VisitAt)
            .ToList();
    }

    private async Task<Doctor?> GetCurrentDoctor()
    {
        var userId = CurrentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId))
            return null;

        var doctors = await UnitOfWork.DoctorRepository.GetWhereAsync(
            doctor => doctor.UserId == userId && doctor.DeleteStatusId == NotDeleted,
            "User,Specialization");

        return doctors.FirstOrDefault();
    }

    private static MedicalRecordDto MapToDto(MedicalRecord record, List<UploadedAttachment> attachments)
    {
        var doctor = record.Doctor;

        var prescriptions = record.Prescriptions?.Where(prescription => prescription.DeleteStatusId == NotDeleted).ToList()
                            ?? new List<Prescription>();

        var items = prescriptions
            .SelectMany(prescription => prescription.Items ?? new List<PrescriptionItem>())
            .Where(item => item.DeleteStatusId == NotDeleted)
            .Select(item => new PrescriptionItemDto
            {
                MedicationName = item.MedicationName,
                Dosage = item.Dosage,
                Frequency = item.Frequency,
                Duration = item.Duration,
                Instructions = item.Instructions
            })
            .ToList();

        return new MedicalRecordDto
        {
            MedicalRecordId = record.MedicalRecordId,
            AppointmentId = record.AppointmentId,
            PatientId = record.PatientId,
            DoctorId = record.DoctorId,
            PatientName = string.IsNullOrWhiteSpace(record.Patient?.User?.FullName ?? record.Patient?.Name)
                ? string.Empty
                : (record.Patient!.User?.FullName ?? record.Patient!.Name)!.Trim(),
            CreatedAt = record.CreationTime,
            VisitAt = record.Appointment?.StartAt ?? record.CreationTime,
            DoctorName = string.IsNullOrWhiteSpace(doctor?.User?.FullName) ? "MediCare Doctor" : doctor!.User!.FullName!.Trim(),
            SpecializationName = doctor?.Specialization == null
                ? string.Empty
                : (string.IsNullOrWhiteSpace(doctor.Specialization.EnName) ? doctor.Specialization.ArName : doctor.Specialization.EnName),
            ClinicName = record.Appointment?.Slot?.ClinicDoctor?.Clinic == null
                ? string.Empty
                : (string.IsNullOrWhiteSpace(record.Appointment.Slot.ClinicDoctor.Clinic.EnName)
                    ? record.Appointment.Slot.ClinicDoctor.Clinic.ArName
                    : record.Appointment.Slot.ClinicDoctor.Clinic.EnName),
            Symptoms = record.Symptoms,
            Diagnosis = record.Diagnosis,
            TreatmentNotes = record.TreatmentNotes,
            PrescriptionInstructions = prescriptions.Select(prescription => prescription.GeneralInstructions)
                .FirstOrDefault(instructions => !string.IsNullOrWhiteSpace(instructions)),
            PrescriptionItems = items,
            Attachments = attachments.Select(attachment => new MedicalRecordAttachmentDto
            {
                UploadedAttachmentId = attachment.UploadedAttachmentId,
                FileName = attachment.FileName,
                ContentType = attachment.ContentType,
                FileSize = attachment.FileSize,
                AttachmentTypeId = attachment.AttachmentTypeId,
                AttachmentTypeName = AttachmentTypeName(attachment.AttachmentTypeId)
            }).ToList(),
            PrescriptionsCount = prescriptions.Count
        };
    }

    private static string AttachmentTypeName(int attachmentTypeId)
    {
        return Enum.IsDefined(typeof(AttachmentType), attachmentTypeId)
            ? ((AttachmentType)attachmentTypeId).ToString()
            : AttachmentType.Other.ToString();
    }
}
