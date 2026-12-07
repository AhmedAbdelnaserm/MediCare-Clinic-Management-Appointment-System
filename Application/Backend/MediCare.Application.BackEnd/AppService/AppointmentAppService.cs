using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.AppointmentDto;
using MediCare.Application.BackEnd.Dto.ClinicAppointmentDto;
using MediCare.Application.BackEnd.Localization;
using MediCare.Common.Dto;
using MediCare.Common.Enum;
using MediCare.Common.Helper;
using MediCare.Common.Helper;
using MediCare.Common.Helper;
using MediCare.Common.Interface;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IUnitOfWork;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.Extensions.Logging;

namespace MediCare.Application.BackEnd.AppService;

public class AppointmentAppService : BaseAppService, IAppointmentAppService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    private readonly INotificationPublisher _notifications;

    public AppointmentAppService(
        IMapper mapper,
        ILocalizationService localization,
        ILogger<AppointmentAppService> logger,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        INotificationPublisher notifications)
        : base(mapper, localization, logger, unitOfWork, currentUser)
    {
        _notifications = notifications;
    }

    public async Task<ResponseDto<List<AppointmentDto>>> GetMyDoctorAppointments(string? scope = null, int? statusId = null)
    {
        var response = new ResponseDto<List<AppointmentDto>>();

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var appointments = await UnitOfWork.AppointmentRepository.GetByDoctorId(doctor.DoctorId);

        var filtered = ApplyScope(appointments, scope);

        if (statusId.HasValue)
            filtered = filtered.Where(appointment => appointment.AppointmentStatusId == statusId.Value);

        return response.GetSuccessResponse(filtered.Select(MapToDto).ToList(), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<AppointmentDto>>> GetMyPatientAppointments(string? scope = null)
    {
        var response = new ResponseDto<List<AppointmentDto>>();

        var patient = await GetCurrentPatient();

        if (patient == null)
            return response.GetErrorResponse("Patient profile was not found for the current user.");

        var appointments = await UnitOfWork.AppointmentRepository.GetByPatientId(patient.PatientId);

        var filtered = ApplyScope(appointments, scope);

        return response.GetSuccessResponse(filtered.Select(MapToDto).ToList(), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<PatientAppointmentDetailsDto>> GetMyAppointmentDetails(int appointmentId)
    {
        var response = new ResponseDto<PatientAppointmentDetailsDto>();

        if (appointmentId <= default(int))
            return response.GetErrorResponse(Localization.InvalidData);

        var patient = await GetCurrentPatient();

        if (patient == null)
            return response.GetErrorResponse("Patient profile was not found for the current user.");

        var appointment = await UnitOfWork.AppointmentRepository.GetAppointment(appointmentId);

        // Own appointments only: an id from the URL never reaches somebody else's visit.
        if (appointment == null || appointment.PatientId != patient.PatientId)
            return response.GetErrorResponse("This appointment was not found.");

        var details = new PatientAppointmentDetailsDto
        {
            AppointmentId = appointment.AppointmentId,
            PatientId = appointment.PatientId,
            DoctorId = appointment.Slot?.ClinicDoctor?.DoctorId ?? 0,
            ClinicId = appointment.Slot?.ClinicDoctor?.ClinicId ?? 0,
            StartAt = appointment.StartAt,
            EndAt = appointment.EndAt,
            AppointmentStatusId = appointment.AppointmentStatusId,
            StatusName = StatusName(appointment.AppointmentStatusId),
            PatientName = DisplayName(appointment.Patient?.User?.FullName ?? appointment.Patient?.Name),
            DoctorName = DisplayName(appointment.Slot?.ClinicDoctor?.Doctor?.User?.FullName),
            SpecializationName = SpecializationName(appointment.Slot?.ClinicDoctor?.Doctor?.Specialization),
            ClinicName = ClinicName(appointment.Slot?.ClinicDoctor?.Clinic),
            CancellationReason = appointment.CancellationReason,
            CanReschedule = appointment.AppointmentStatusId == (int)AppointmentStatus.Confirmed
                            && appointment.StartAt > ClinicClock.Now
        };

        return response.GetSuccessResponse(details, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<ClinicSlotDto>>> GetMyBookableSlots(int doctorId, int? clinicId = null, DateTime? date = null)
    {
        var response = new ResponseDto<List<ClinicSlotDto>>();

        if (doctorId <= default(int))
            return response.GetErrorResponse("This doctor was not found.");

        var patient = await GetCurrentPatient();

        if (patient == null)
            return response.GetErrorResponse("Patient profile was not found for the current user.");

        var day = (date ?? ClinicClock.Today).Date;
        var from = day <= ClinicClock.Today ? ClinicClock.Now : day;
        var dayEnd = day.AddDays(1);

        if (await IsDoctorOnLeave(doctorId, day))
            return response.GetSuccessResponse(new List<ClinicSlotDto>(), "This doctor is off on that day.");

        var slots = await UnitOfWork.SlotRepository.GetWhereAsync(
            slot => slot.ClinicDoctor.DoctorId == doctorId
                    && slot.ClinicDoctor.IsActive
                    && slot.IsAvailable
                    && slot.SlotDateTime >= from
                    && slot.SlotDateTime < dayEnd
                    && slot.DeleteStatusId == NotDeleted,
            "ClinicDoctor.Doctor.User,ClinicDoctor.Doctor.Specialization,ClinicDoctor.Clinic");

        var result = slots
            .Where(slot => !clinicId.HasValue || slot.ClinicDoctor?.ClinicId == clinicId.Value)
            .OrderBy(slot => slot.SlotDateTime)
            .Take(200)
            .Select(slot => new ClinicSlotDto
            {
                SlotId = slot.SlotId,
                DoctorId = slot.ClinicDoctor?.DoctorId ?? 0,
                DoctorName = DisplayName(slot.ClinicDoctor?.Doctor?.User?.FullName),
                SpecializationName = SpecializationName(slot.ClinicDoctor?.Doctor?.Specialization),
                ClinicId = slot.ClinicDoctor?.ClinicId ?? 0,
                ClinicName = ClinicName(slot.ClinicDoctor?.Clinic),
                StartAt = slot.SlotDateTime,
                DurationMinutes = slot.ClinicDoctor?.ConsultationDurationMinutes ?? 30
            })
            .ToList();

        return response.GetSuccessResponse(result, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<AppointmentDto>> BookMyAppointment(int slotId)
    {
        var response = new ResponseDto<AppointmentDto>();

        if (slotId <= default(int))
            return response.GetErrorResponse("Choose a free slot.");

        var patient = await GetCurrentPatient();

        if (patient == null)
            return response.GetErrorResponse("Patient profile was not found for the current user.");

        var slot = await UnitOfWork.SlotRepository.FirstOrDefaultAsync(
            item => item.SlotId == slotId && item.DeleteStatusId == NotDeleted,
            "ClinicDoctor.Doctor.User,ClinicDoctor.Doctor.Specialization,ClinicDoctor.Clinic");

        if (slot == null)
            return response.GetErrorResponse("This slot was not found.");

        if (!slot.IsAvailable)
            return response.GetErrorResponse("This slot is already booked.");

        if (slot.SlotDateTime <= ClinicClock.Now)
            return response.GetErrorResponse("This slot has already passed.");

        if (slot.ClinicDoctor?.IsActive == false)
            return response.GetErrorResponse("This doctor is not taking bookings right now.");

        var duration = slot.ClinicDoctor?.ConsultationDurationMinutes ?? 30;
        var newStart = slot.SlotDateTime;
        var newEnd = newStart.AddMinutes(duration <= 0 ? 30 : duration);

        if (await IsDoctorOnLeave(slot.ClinicDoctor?.DoctorId ?? 0, newStart.Date))
            return response.GetErrorResponse("This doctor is off on that day. Pick another date.");

        // Overlap in either direction counts: a visit that starts during another
        // one, or one that is still running when the new one starts.
        var clash = await UnitOfWork.AppointmentRepository.GetWhereAsync(
            item => item.PatientId == patient.PatientId
                    && item.StartAt < newEnd
                    && newStart < item.EndAt
                    && item.AppointmentStatusId != (int)AppointmentStatus.Cancelled
                    && item.DeleteStatusId == NotDeleted);

        if (clash.Count > 0)
            return response.GetErrorResponse("This time overlaps another appointment of yours. Pick a slot that starts after it ends.");

        var userId = CurrentUser.UserId;

        var appointment = new Appointment
        {
            PatientId = patient.PatientId,
            SlotId = slot.SlotId,
            StartAt = slot.SlotDateTime,
            EndAt = slot.SlotDateTime.AddMinutes(duration <= 0 ? 30 : duration),
            AppointmentStatusId = (int)AppointmentStatus.Confirmed,
            BookedByUserId = userId,
            CreationTime = DateTime.UtcNow,
            CreatorUserId = userId,
            DeleteStatusId = NotDeleted
        };

        slot.IsAvailable = false;

        try
        {
            await UnitOfWork.AppointmentRepository.CreateAsync(appointment);

            UnitOfWork.SlotRepository.Update(slot);

            var when = appointment.StartAt.ToString("ddd d MMM, hh:mm tt");
            var patientName = DisplayName(patient.User?.FullName ?? patient.Name);

            await _notifications.PublishAsync(
                slot.ClinicDoctor?.Doctor?.UserId,
                "New booking",
                $"{patientName} · {when} · {ClinicName(slot.ClinicDoctor?.Clinic)}",
                "/Doctor/Appointments",
                "calendar-plus",
                "violet",
                "appointment");

            await _notifications.PublishAsync(
                patient.UserId,
                "Appointment booked",
                $"{when} with Dr. {DisplayName(slot.ClinicDoctor?.Doctor?.User?.FullName)} · {ClinicName(slot.ClinicDoctor?.Clinic)}",
                "/Patient/Appointments",
                "calendar-plus",
                "violet",
                "appointment");

            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Patient booking of slot {SlotId} failed", slot.SlotId);

            return response.GetErrorResponse("The appointment could not be booked. Please try again.");
        }

        appointment.Patient = patient;
        appointment.Slot = slot;

        return response.GetSuccessResponse(MapToDto(appointment), "Your appointment was booked.");
    }

    public async Task<ResponseDto<AppointmentDto>> RescheduleMyAppointment(int appointmentId, int newSlotId)
    {
        var response = new ResponseDto<AppointmentDto>();

        if (appointmentId <= default(int) || newSlotId <= default(int))
            return response.GetErrorResponse(Localization.InvalidData);

        var patient = await GetCurrentPatient();

        if (patient == null)
            return response.GetErrorResponse("Patient profile was not found for the current user.");

        var appointment = await UnitOfWork.AppointmentRepository.GetAppointment(appointmentId);

        // Own appointments only: an id from the URL never reaches somebody else's visit.
        if (appointment == null || appointment.PatientId != patient.PatientId)
            return response.GetErrorResponse("This appointment was not found.");

        if (appointment.AppointmentStatusId != (int)AppointmentStatus.Confirmed)
            return response.GetErrorResponse("Only a confirmed appointment can be rescheduled.");

        if (appointment.StartAt <= ClinicClock.Now)
            return response.GetErrorResponse("A past appointment cannot be rescheduled.");

        var newSlot = await UnitOfWork.SlotRepository.FirstOrDefaultAsync(
            item => item.SlotId == newSlotId && item.DeleteStatusId == NotDeleted,
            "ClinicDoctor.Doctor.User,ClinicDoctor.Doctor.Specialization,ClinicDoctor.Clinic");

        if (newSlot == null)
            return response.GetErrorResponse("This slot was not found.");

        if (!newSlot.IsAvailable)
            return response.GetErrorResponse("This slot is already booked.");

        if (newSlot.SlotDateTime <= ClinicClock.Now)
            return response.GetErrorResponse("This slot has already passed.");

        if (newSlot.ClinicDoctor?.DoctorId != appointment.Slot?.ClinicDoctor?.DoctorId)
            return response.GetErrorResponse("Pick a slot with the same doctor.");

        if (newSlot.SlotId == appointment.SlotId)
            return response.GetErrorResponse("This is already your appointment time.");

        var duration = newSlot.ClinicDoctor?.ConsultationDurationMinutes ?? 30;
        var newStart = newSlot.SlotDateTime;
        var newEnd = newStart.AddMinutes(duration <= 0 ? 30 : duration);

        if (await IsDoctorOnLeave(newSlot.ClinicDoctor?.DoctorId ?? 0, newStart.Date))
            return response.GetErrorResponse("This doctor is off on that day. Pick another date.");

        var clash = await UnitOfWork.AppointmentRepository.GetWhereAsync(
            item => item.PatientId == patient.PatientId
                    && item.AppointmentId != appointment.AppointmentId
                    && item.StartAt < newEnd
                    && newStart < item.EndAt
                    && item.AppointmentStatusId != (int)AppointmentStatus.Cancelled
                    && item.DeleteStatusId == NotDeleted);

        if (clash.Count > 0)
            return response.GetErrorResponse("This time overlaps another appointment of yours. Pick a slot that starts after it ends.");

        var oldSlot = await UnitOfWork.SlotRepository.FirstOrDefaultAsync(
            item => item.SlotId == appointment.SlotId);

        var userId = CurrentUser.UserId;

        appointment.SlotId = newSlot.SlotId;
        appointment.StartAt = newSlot.SlotDateTime;
        appointment.EndAt = newSlot.SlotDateTime.AddMinutes(duration <= 0 ? 30 : duration);
        appointment.LastModificationTime = DateTime.UtcNow;
        appointment.LastModifierUserId = userId;

        newSlot.IsAvailable = false;

        // Only a slot that has not happened yet goes back to the pool.
        if (oldSlot != null && oldSlot.SlotDateTime > ClinicClock.Now)
            oldSlot.IsAvailable = true;

        try
        {
            UnitOfWork.AppointmentRepository.Update(appointment);

            UnitOfWork.SlotRepository.Update(newSlot);

            if (oldSlot != null)
                UnitOfWork.SlotRepository.Update(oldSlot);

            var when = appointment.StartAt.ToString("ddd d MMM, hh:mm tt");
            var patientName = DisplayName(patient.User?.FullName ?? patient.Name);

            await _notifications.PublishAsync(
                newSlot.ClinicDoctor?.Doctor?.UserId,
                "Appointment rescheduled",
                $"{patientName} moved their visit to {when}",
                "/Doctor/Appointments",
                "calendar-check",
                "orange",
                "appointment");

            await _notifications.PublishAsync(
                patient.UserId,
                "Appointment rescheduled",
                $"Your visit moved to {when}",
                "/Patient/Appointments",
                "calendar-check",
                "orange",
                "appointment");

            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Rescheduling appointment {AppointmentId} to slot {SlotId} failed", appointmentId, newSlotId);

            return response.GetErrorResponse("The appointment could not be rescheduled. Please try again.");
        }

        appointment.Slot = newSlot;
        appointment.Patient = patient;

        return response.GetSuccessResponse(MapToDto(appointment), "Your appointment was rescheduled.");
    }

    public async Task<ResponseDto<bool>> CancelMyAppointment(int appointmentId, string? reason = null)
    {
        var response = new ResponseDto<bool>();

        if (appointmentId <= default(int))
            return response.GetErrorResponse(Localization.InvalidData);

        var patient = await GetCurrentPatient();

        if (patient == null)
            return response.GetErrorResponse("Patient profile was not found for the current user.");

        var appointment = await UnitOfWork.AppointmentRepository.GetAppointment(appointmentId);

        // Own appointments only: an id from the URL never reaches somebody else's visit.
        if (appointment == null || appointment.PatientId != patient.PatientId)
            return response.GetErrorResponse("This appointment was not found.");

        if (appointment.AppointmentStatusId == (int)AppointmentStatus.Cancelled)
            return response.GetErrorResponse("This appointment is already cancelled.");

        if (appointment.AppointmentStatusId != (int)AppointmentStatus.Confirmed)
            return response.GetErrorResponse("Only a confirmed appointment can be cancelled.");

        if (appointment.StartAt <= ClinicClock.Now)
            return response.GetErrorResponse("A past appointment cannot be cancelled.");

        var cleanReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();

        if (cleanReason != null && cleanReason.Length > 300)
            cleanReason = cleanReason[..300];

        var slot = await UnitOfWork.SlotRepository.FirstOrDefaultAsync(item => item.SlotId == appointment.SlotId);

        appointment.AppointmentStatusId = (int)AppointmentStatus.Cancelled;
        appointment.CancelledAtUtc = DateTime.UtcNow;
        appointment.CancellationReason = cleanReason;
        appointment.LastModificationTime = DateTime.UtcNow;
        appointment.LastModifierUserId = CurrentUser.UserId;

        // Only a slot that has not happened yet goes back to the pool.
        if (slot != null && slot.SlotDateTime > ClinicClock.Now)
        {
            slot.IsAvailable = true;
            UnitOfWork.SlotRepository.Update(slot);
        }

        try
        {
            UnitOfWork.AppointmentRepository.Update(appointment);

            var when = appointment.StartAt.ToString("ddd d MMM, hh:mm tt");
            var patientName = DisplayName(patient.User?.FullName ?? patient.Name);

            await _notifications.PublishAsync(
                appointment.Slot?.ClinicDoctor?.Doctor?.UserId,
                "Appointment cancelled",
                $"{patientName} cancelled the visit on {when}",
                "/Doctor/Appointments",
                "calendar",
                "orange",
                "appointment");

            await _notifications.PublishAsync(
                patient.UserId,
                "Appointment cancelled",
                $"You cancelled the visit on {when}",
                "/Patient/Appointments",
                "calendar",
                "orange",
                "appointment");

            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Patient cancelling appointment {AppointmentId} failed", appointmentId);

            return response.GetErrorResponse("The appointment could not be cancelled. Please try again.");
        }

        return response.GetSuccessResponse(true, "Your appointment was cancelled.");
    }

    /// <summary>Closes one of the signed in doctor's visits as completed or a
    /// no-show. The visit has to be theirs, confirmed, and already started.</summary>
    public async Task<ResponseDto<bool>> CloseMyAppointment(int appointmentId, int statusId)
    {
        var response = new ResponseDto<bool>();

        if (statusId != (int)AppointmentStatus.Completed && statusId != (int)AppointmentStatus.NoShow)
            return response.GetErrorResponse("Choose Completed or No Show.");

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var appointment = await UnitOfWork.AppointmentRepository.GetAppointment(appointmentId);

        // The id comes from the form, so it has to belong to this doctor.
        if (appointment == null || appointment.Slot?.ClinicDoctor?.DoctorId != doctor.DoctorId)
            return response.GetErrorResponse("This appointment was not found.");

        if (appointment.AppointmentStatusId == statusId)
            return response.GetSuccessResponse(true, "This visit already has that status.");

        if (appointment.AppointmentStatusId != (int)AppointmentStatus.Confirmed)
            return response.GetErrorResponse("Only a confirmed visit can be closed.");

        if (appointment.StartAt > ClinicClock.Now)
            return response.GetErrorResponse("This visit has not started yet.");

        appointment.AppointmentStatusId = statusId;
        appointment.LastModificationTime = DateTime.UtcNow;
        appointment.LastModifierUserId = CurrentUser.UserId;

        UnitOfWork.AppointmentRepository.Update(appointment);

        try
        {
            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Closing appointment {AppointmentId} failed", appointmentId);

            return response.GetErrorResponse("The visit status could not be saved. Please try again.");
        }

        return response.GetSuccessResponse(true, statusId == (int)AppointmentStatus.Completed
            ? "Visit marked as completed."
            : "Visit marked as a no-show.");
    }

    public async Task<ResponseDto<List<DoctorScheduleItemDto>>> GetMyDoctorSchedule()
    {
        var response = new ResponseDto<List<DoctorScheduleItemDto>>();

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var clinicDoctors = await UnitOfWork.ClinicDoctorRepository.GetWhereAsync(
            clinicDoctor => clinicDoctor.DoctorId == doctor.DoctorId
                            && clinicDoctor.DeleteStatusId == NotDeleted,
            "Clinic,Doctor,WorkingHours");

        var schedule = clinicDoctors
            .SelectMany(clinicDoctor => clinicDoctor.WorkingHours
                .Where(hour => hour.DeleteStatusId == NotDeleted)
                .Select(hour => new DoctorScheduleItemDto
                {
                    ClinicId = clinicDoctor.ClinicId,
                    ClinicName = ClinicName(clinicDoctor.Clinic),
                    DayOfWeek = hour.DayOfWeek,
                    StartTime = hour.StartTime,
                    EndTime = hour.EndTime,
                    ConsultationDurationMinutes = clinicDoctor.ConsultationDurationMinutes,
                    ConsultationFee = clinicDoctor.Doctor.ConsultationFee,
                    IsActive = clinicDoctor.IsActive
                }))
            .OrderBy(item => item.ClinicName)
            .ThenBy(item => item.DayOfWeek)
            .ThenBy(item => item.StartTime)
            .ToList();

        return response.GetSuccessResponse(schedule, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<DoctorPatientDto>>> GetMyDoctorPatients(string? term = null)
    {
        var response = new ResponseDto<List<DoctorPatientDto>>();

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var appointments = await UnitOfWork.AppointmentRepository.GetByDoctorId(doctor.DoctorId);

        var patients = await UnitOfWork.PatientRepository.GetPatients();

        var records = await UnitOfWork.MedicalRecordRepository.GetWhereAsync(
            record => record.DoctorId == doctor.DoctorId && record.DeleteStatusId == NotDeleted);

        var now = ClinicClock.Now;
        var normalizedTerm = string.IsNullOrWhiteSpace(term) ? null : term.Trim().ToLowerInvariant();

        var result = appointments
            .GroupBy(appointment => appointment.PatientId)
            .Select(group =>
            {
                var patient = patients.FirstOrDefault(item => item.PatientId == group.Key);
                var name = DisplayName(patient?.User?.FullName ?? patient?.Name);

                return new DoctorPatientDto
                {
                    PatientId = group.Key,
                    PatientName = name,
                    Gender = GenderName(patient?.GenderId),
                    DateOfBirth = patient?.DateOfBirth,
                    VisitsCount = group.Count(appointment => appointment.StartAt < now
                                                          && appointment.AppointmentStatusId != (int)AppointmentStatus.Cancelled),
                    LastVisitAt = group
                        .Where(appointment => appointment.StartAt < now
                                              && appointment.AppointmentStatusId != (int)AppointmentStatus.Cancelled)
                        .OrderByDescending(appointment => appointment.StartAt)
                        .Select(appointment => (DateTime?)appointment.StartAt)
                        .FirstOrDefault(),
                    NextVisitAt = group
                        .Where(appointment => appointment.StartAt >= now)
                        .OrderBy(appointment => appointment.StartAt)
                        .Select(appointment => (DateTime?)appointment.StartAt)
                        .FirstOrDefault(),
                    RecordsCount = records.Count(record => record.PatientId == group.Key)
                };
            })
            .Where(patient => normalizedTerm == null || patient.PatientName.ToLowerInvariant().Contains(normalizedTerm))
            .OrderByDescending(patient => patient.NextVisitAt ?? DateTime.MinValue)
            .ThenBy(patient => patient.PatientName)
            .ToList();

        return response.GetSuccessResponse(result, Localization.GeneralSuccess);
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

    private async Task<Patient?> GetCurrentPatient()
    {
        var userId = CurrentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId))
            return null;

        return await UnitOfWork.PatientRepository.GetByUserId(userId, "User");
    }

    private static IEnumerable<Appointment> ApplyScope(IEnumerable<Appointment> appointments, string? scope)
    {
        var today = ClinicClock.Today;
        var tomorrow = today.AddDays(1);
        var now = ClinicClock.Now;

        return (scope ?? "all").ToLowerInvariant() switch
        {
            "today" => appointments
                .Where(appointment => appointment.StartAt >= today && appointment.StartAt < tomorrow)
                .OrderBy(appointment => appointment.StartAt),
            // A cancelled visit is never upcoming, even before its time has passed.
            "upcoming" => appointments
                .Where(appointment => appointment.StartAt >= now
                                      && appointment.AppointmentStatusId != (int)AppointmentStatus.Cancelled)
                .OrderBy(appointment => appointment.StartAt),
            "past" => appointments
                .Where(appointment => appointment.StartAt < now)
                .OrderByDescending(appointment => appointment.StartAt),
            _ => appointments.OrderByDescending(appointment => appointment.StartAt)
        };
    }

    private static AppointmentDto MapToDto(Appointment appointment)
    {
        var clinicDoctor = appointment.Slot?.ClinicDoctor;
        var doctor = clinicDoctor?.Doctor;

        return new AppointmentDto
        {
            AppointmentId = appointment.AppointmentId,
            PatientId = appointment.PatientId,
            DoctorId = clinicDoctor?.DoctorId ?? 0,
            ClinicId = clinicDoctor?.ClinicId ?? 0,
            StartAt = appointment.StartAt,
            EndAt = appointment.EndAt,
            AppointmentStatusId = appointment.AppointmentStatusId,
            StatusName = StatusName(appointment.AppointmentStatusId),
            PatientName = DisplayName(appointment.Patient?.User?.FullName ?? appointment.Patient?.Name),
            DoctorName = DisplayName(doctor?.User?.FullName),
            SpecializationName = SpecializationName(doctor?.Specialization),
            ClinicName = ClinicName(clinicDoctor?.Clinic)
        };
    }

    private static string StatusName(int statusId) => statusId switch
    {
        (int)AppointmentStatus.Confirmed => "Confirmed",
        (int)AppointmentStatus.Cancelled => "Cancelled",
        (int)AppointmentStatus.Completed => "Completed",
        (int)AppointmentStatus.NoShow => "No Show",
        _ => "Pending"
    };

    private static string GenderName(string? genderId)
        => int.TryParse(genderId, out var id) && Enum.IsDefined(typeof(GenderEnum), id)
            ? ((GenderEnum)id).ToString()
            : string.Empty;

    /// <summary>True when the doctor has a saved leave row covering this day.</summary>
    private async Task<bool> IsDoctorOnLeave(int doctorId, DateTime day)
    {
        if (doctorId <= default(int))
            return false;

        var leaves = await UnitOfWork.DoctorTimeOffRepository.GetCovering(doctorId, day, day);

        return leaves.Count > 0;
    }

    private static string DisplayName(string? fullName) =>
        string.IsNullOrWhiteSpace(fullName) ? "MediCare User" : fullName.Trim();

    private static string SpecializationName(Specialization? specialization)
    {
        if (specialization == null)
            return string.Empty;

        return string.IsNullOrWhiteSpace(specialization.EnName)
            ? specialization.ArName
            : specialization.EnName;
    }

    private static string ClinicName(Clinic? clinic)
    {
        if (clinic == null)
            return string.Empty;

        return string.IsNullOrWhiteSpace(clinic.EnName) ? clinic.ArName : clinic.EnName;
    }
}
