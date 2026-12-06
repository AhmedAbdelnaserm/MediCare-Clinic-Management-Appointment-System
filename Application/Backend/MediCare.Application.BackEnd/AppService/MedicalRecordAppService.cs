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

        // A doctor reads only the records written under their own name,
        // and only the latest version of each; older versions open through History.
        var records = (await UnitOfWork.MedicalRecordRepository.GetByPatientAndDoctor(patientId, doctor.DoctorId))
            .Where(record => record.IsCurrent)
            .ToList();

        return response.GetSuccessResponse(await MapList(records), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<MedicalRecordDto>>> GetMyDoctorRecords(string? term = null)
    {
        var response = new ResponseDto<List<MedicalRecordDto>>();

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var records = await UnitOfWork.MedicalRecordRepository.GetWhereAsync(
            record => record.DoctorId == doctor.DoctorId && record.IsCurrent && record.DeleteStatusId == NotDeleted,
            "Doctor.User,Doctor.Specialization,Patient.User,Appointment.Slot.ClinicDoctor.Clinic,Prescriptions,Prescriptions.Items");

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

        var records = (await UnitOfWork.MedicalRecordRepository.GetByPatientId(patient.PatientId))
            .Where(record => record.IsCurrent)
            .ToList();

        return response.GetSuccessResponse(await MapList(records), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<MedicalRecordDto>> CreateRecord(CreateMedicalRecordRequestDto request)
    {
        var response = new ResponseDto<MedicalRecordDto>();

        if (request == null || request.AppointmentId <= default(int) || string.IsNullOrWhiteSpace(request.Diagnosis))
            return response.GetErrorResponse("A visit and a diagnosis are required.");

        var textError = ValidateTexts(request.Diagnosis, request.Symptoms, request.TreatmentNotes, request.PrescriptionInstructions, request.PrescriptionItems);
        if (textError != null)
            return response.GetErrorResponse(textError);

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var appointment = await UnitOfWork.AppointmentRepository.GetAppointment(request.AppointmentId);

        // The visit has to belong to this doctor: the id comes from the form, so it
        // cannot be trusted to point at someone else's patient.
        if (appointment == null || appointment.Slot?.ClinicDoctor?.DoctorId != doctor.DoctorId)
            return response.GetErrorResponse("This visit is not one of your appointments.");

        var alreadyWritten = await UnitOfWork.MedicalRecordRepository.GetAnyAsync(
            record => record.AppointmentId == appointment.AppointmentId && record.IsCurrent && record.DeleteStatusId == NotDeleted);

        if (alreadyWritten)
            return response.GetErrorResponse("This visit already has a medical record.");

        var files = request.Attachments?.Where(file => file.Content != null && file.Length > 0).ToList() ?? new();

        var fileError = ValidateFiles(files);

        if (fileError != null)
            return response.GetErrorResponse(fileError);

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

    /// <summary>One version of one record, for the doctor who wrote it. Used by
    /// the edit form (current version) and the history page (any version).</summary>
    public async Task<ResponseDto<MedicalRecordDto>> GetMyDoctorRecord(int recordId)
    {
        var response = new ResponseDto<MedicalRecordDto>();

        if (recordId <= default(int))
            return response.GetErrorResponse(Localization.InvalidData);

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var record = await UnitOfWork.MedicalRecordRepository.FirstOrDefaultAsync(
            item => item.MedicalRecordId == recordId && item.DeleteStatusId == NotDeleted,
            "Doctor.User,Doctor.Specialization,Patient.User,Appointment.Slot.ClinicDoctor.Clinic,Prescriptions,Prescriptions.Items");

        // The id comes from the URL, so it must never reach another doctor's record.
        if (record == null || record.DoctorId != doctor.DoctorId)
            return response.GetErrorResponse("This record was not found.");

        var mapped = await MapList(new List<MedicalRecord> { record });

        if (mapped.Count == 0)
            return response.GetErrorResponse("This record was not found.");

        return response.GetSuccessResponse(mapped[0], Localization.GeneralSuccess);
    }

    /// <summary>Every version of one record, newest first, for the doctor who wrote it.</summary>
    public async Task<ResponseDto<List<MedicalRecordDto>>> GetRecordHistory(int recordId)
    {
        var response = new ResponseDto<List<MedicalRecordDto>>();

        if (recordId <= default(int))
            return response.GetErrorResponse(Localization.InvalidData);

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var record = await UnitOfWork.MedicalRecordRepository.FirstOrDefaultAsync(
            item => item.MedicalRecordId == recordId && item.DeleteStatusId == NotDeleted);

        if (record == null || record.DoctorId != doctor.DoctorId)
            return response.GetErrorResponse("This record was not found.");

        var rootId = record.RootRecordId ?? record.MedicalRecordId;

        var versions = await UnitOfWork.MedicalRecordRepository.GetWhereAsync(
            item => (item.MedicalRecordId == rootId || item.RootRecordId == rootId)
                    && item.DeleteStatusId == NotDeleted,
            "Doctor.User,Doctor.Specialization,Patient.User,Appointment.Slot.ClinicDoctor.Clinic,Prescriptions,Prescriptions.Items");

        var mapped = await MapList(versions);

        // Order by id, not CreationTime: legacy rows mix local and UTC clocks,
        // while identity ids always grow with each new version.
        return response.GetSuccessResponse(
            mapped.OrderByDescending(item => item.MedicalRecordId).ToList(),
            Localization.GeneralSuccess);
    }

    /// <summary>Edits a record without erasing the old version: the old one is
    /// kept (IsCurrent = false) and the edited content is saved as the new
    /// current version of the same record.</summary>
    public async Task<ResponseDto<MedicalRecordDto>> ReviseRecord(int recordId, CreateMedicalRecordRequestDto request)
    {
        var response = new ResponseDto<MedicalRecordDto>();

        if (recordId <= default(int) || request == null || string.IsNullOrWhiteSpace(request.Diagnosis))
            return response.GetErrorResponse("A diagnosis is required.");

        var textError = ValidateTexts(request.Diagnosis, request.Symptoms, request.TreatmentNotes, request.PrescriptionInstructions, request.PrescriptionItems);
        if (textError != null)
            return response.GetErrorResponse(textError);

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var record = await UnitOfWork.MedicalRecordRepository.FirstOrDefaultAsync(
            item => item.MedicalRecordId == recordId && item.DeleteStatusId == NotDeleted,
            "Doctor.User,Doctor.Specialization,Patient.User,Appointment.Slot.ClinicDoctor.Clinic,Prescriptions,Prescriptions.Items");

        if (record == null || record.DoctorId != doctor.DoctorId)
            return response.GetErrorResponse("This record was not found.");

        if (!record.IsCurrent)
            return response.GetErrorResponse("Only the latest version of a record can be edited.");

        var files = request.Attachments?.Where(file => file.Content != null && file.Length > 0).ToList() ?? new();

        var fileError = ValidateFiles(files);

        if (fileError != null)
            return response.GetErrorResponse(fileError);

        var userId = CurrentUser.UserId;
        var rootId = record.RootRecordId ?? record.MedicalRecordId;

        var revision = new MedicalRecord
        {
            AppointmentId = record.AppointmentId,
            PatientId = record.PatientId,
            DoctorId = record.DoctorId,
            IsCurrent = true,
            RootRecordId = rootId,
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
            revision.Prescriptions.Add(new Prescription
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

        record.IsCurrent = false;
        record.LastModificationTime = DateTime.UtcNow;
        record.LastModifierUserId = userId;

        try
        {
            UnitOfWork.MedicalRecordRepository.Update(record);

            await UnitOfWork.MedicalRecordRepository.CreateAsync(revision);

            await UnitOfWork.Commit();

            await _notifications.PublishAsync(
                record.Patient?.UserId,
                "Medical record updated",
                $"{revision.Diagnosis} · {doctor.User?.FullName ?? "your doctor"}",
                "/Patient/Records",
                "file-text",
                "violet",
                "record");

            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Revising medical record {RecordId} failed", recordId);

            return response.GetErrorResponse("The record could not be updated. Please try again.");
        }

        var attachments = await SaveAttachments(revision, files, userId);

        revision.Appointment = record.Appointment;
        revision.Doctor = record.Doctor;
        revision.Patient = record.Patient!;

        return response.GetSuccessResponse(MapToDto(revision, attachments), "The record was updated. The previous version is kept in the history.");
    }

    private static string? ValidateFiles(List<AttachmentUploadDto> files)
    {
        if (files.Count > MaxAttachmentsPerRecord)
            return $"You can attach up to {MaxAttachmentsPerRecord} files to one record.";

        foreach (var file in files)
        {
            if (file.Length > MaxAttachmentBytes)
                return $"\"{file.FileName}\" is larger than 10 MB.";

            if (!AllowedExtensions.ContainsKey(Path.GetExtension(file.FileName)))
                return $"\"{file.FileName}\" is not an accepted file type. Use PDF, image, Word or text.";

            if (!ContentMatchesExtension(file))
                return $"\"{file.FileName}\" does not look like a real {Path.GetExtension(file.FileName).TrimStart('.').ToUpperInvariant()} file.";
        }

        return null;
    }

    /// <summary>Checks the first bytes of the upload against its extension, so a renamed
    /// program or script cannot be stored as a PDF or image.</summary>
    private static bool ContentMatchesExtension(AttachmentUploadDto file)
    {
        var stream = file.Content;

        if (stream == null || !stream.CanRead)
            return false;

        if (!stream.CanSeek)
            return true;

        var header = new byte[512];
        var start = stream.Position;
        var read = stream.Read(header, 0, header.Length);
        stream.Position = start;

        bool Starts(params byte[] bytes) => read >= bytes.Length && header.Take(bytes.Length).SequenceEqual(bytes);

        return Path.GetExtension(file.FileName).ToLowerInvariant() switch
        {
            ".pdf" => Starts(0x25, 0x50, 0x44, 0x46),
            ".jpg" or ".jpeg" => Starts(0xFF, 0xD8, 0xFF),
            ".png" => Starts(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
            ".webp" => Starts(0x52, 0x49, 0x46, 0x46) && read >= 12 && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
            ".docx" => Starts(0x50, 0x4B, 0x03, 0x04),
            ".doc" => Starts(0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1),
            ".txt" => !header.Take(read).Contains((byte)0) && !Starts(0x4D, 0x5A),
            _ => false
        };
    }

    private const int MaxDiagnosisLength = 500;
    private const int MaxLongTextLength = 4000;
    private const int MaxShortTextLength = 200;
    private const int MaxPrescriptionItems = 20;

    private static string? ValidateTexts(string? diagnosis, string? symptoms, string? notes, string? instructions,
        IEnumerable<PrescriptionItemRequestDto>? items)
    {
        if ((diagnosis ?? string.Empty).Trim().Length > MaxDiagnosisLength)
            return $"The diagnosis can be at most {MaxDiagnosisLength} characters.";

        if ((symptoms ?? string.Empty).Length > MaxLongTextLength
            || (notes ?? string.Empty).Length > MaxLongTextLength
            || (instructions ?? string.Empty).Length > MaxLongTextLength)
            return $"Symptoms, notes and instructions can be at most {MaxLongTextLength} characters each.";

        var list = (items ?? Enumerable.Empty<PrescriptionItemRequestDto>()).ToList();

        if (list.Count > MaxPrescriptionItems)
            return $"A prescription can have at most {MaxPrescriptionItems} medications.";

        if (list.Any(item => new[] { item.MedicationName, item.Dosage, item.Frequency, item.Duration, item.Instructions }
                .Any(value => (value ?? string.Empty).Length > MaxShortTextLength)))
            return $"Each medication field can be at most {MaxShortTextLength} characters.";

        return null;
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

        // A revision starts with no files of its own, so the current version of a record
        // also shows the files attached to its earlier versions (same root record).
        var chainOf = records.ToDictionary(record => record.MedicalRecordId, record => new List<int> { record.MedicalRecordId });

        var rootIds = records
            .Where(record => record.IsCurrent)
            .Select(record => record.RootRecordId ?? record.MedicalRecordId)
            .Distinct()
            .ToList();

        if (rootIds.Count > 0)
        {
            var family = await UnitOfWork.MedicalRecordRepository.GetWhereAsync(
                item => item.DeleteStatusId == NotDeleted
                        && (rootIds.Contains(item.MedicalRecordId)
                            || (item.RootRecordId != null && rootIds.Contains(item.RootRecordId.Value))));

            foreach (var record in records.Where(record => record.IsCurrent))
            {
                var root = record.RootRecordId ?? record.MedicalRecordId;

                chainOf[record.MedicalRecordId] = family
                    .Where(item => item.MedicalRecordId == root || item.RootRecordId == root)
                    .Select(item => item.MedicalRecordId)
                    .Union(new[] { record.MedicalRecordId })
                    .ToList();
            }
        }

        var allIds = chainOf.Values.SelectMany(ids => ids).Distinct().ToList();

        var attachments = await UnitOfWork.UploadedAttachmentRepository.GetWhereAsync(
            attachment => allIds.Contains(attachment.MedicalRecordId) && attachment.DeleteStatusId == NotDeleted);

        var byRecord = attachments
            .GroupBy(attachment => attachment.MedicalRecordId)
            .ToDictionary(group => group.Key, group => group.ToList());

        return records
            .Select(record => MapToDto(
                record,
                chainOf[record.MedicalRecordId]
                    .SelectMany(id => byRecord.TryGetValue(id, out var list) ? list : new List<UploadedAttachment>())
                    .OrderBy(attachment => attachment.UploadedAttachmentId)
                    .ToList()))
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
            IsCurrent = record.IsCurrent,
            RootRecordId = record.RootRecordId,
            PatientGender = int.TryParse(record.Patient?.GenderId, out var genderId) && Enum.IsDefined(typeof(GenderEnum), genderId)
                ? ((GenderEnum)genderId).ToString()
                : string.Empty,
            PatientDateOfBirth = record.Patient?.DateOfBirth,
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
            ConsultationFee = doctor?.ConsultationFee ?? 0,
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
