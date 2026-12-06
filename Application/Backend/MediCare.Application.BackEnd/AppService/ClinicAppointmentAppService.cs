using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.AppointmentDto;
using MediCare.Application.BackEnd.Dto.ClinicAppointmentDto;
using MediCare.Application.BackEnd.Localization;
using MediCare.Common.Dto;
using MediCare.Common.Enum;
using MediCare.Common.Helper;
using MediCare.Common.Helper;
using MediCare.Common.Interface;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IUnitOfWork;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.Extensions.Logging;

namespace MediCare.Application.BackEnd.AppService;

/// <summary>
/// Clinic side of the booking desk. Every query is scoped to the clinic of the
/// signed in clinic admin, so an id coming from a URL can never reach another
/// clinic's patients or appointments.
/// </summary>
public class ClinicAppointmentAppService : BaseAppService, IClinicAppointmentAppService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    private readonly INotificationPublisher _notifications;

    public ClinicAppointmentAppService(
        IMapper mapper,
        ILocalizationService localization,
        ILogger<ClinicAppointmentAppService> logger,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        INotificationPublisher notifications)
        : base(mapper, localization, logger, unitOfWork, currentUser)
    {
        _notifications = notifications;
    }

    public async Task<ResponseDto<List<AppointmentDto>>> GetClinicAppointments(
        string? scope = null, int? statusId = null, string? term = null)
    {
        var response = new ResponseDto<List<AppointmentDto>>();

        var staff = await GetCurrentStaff();

        if (staff == null)
            return response.GetErrorResponse("Clinic admin was not found for the current user.");

        var appointments = await UnitOfWork.AppointmentRepository.GetByClinicId(staff.ClinicId);

        var filtered = ApplyScope(appointments, scope);

        if (statusId.HasValue)
            filtered = filtered.Where(item => item.AppointmentStatusId == statusId.Value);

        if (!string.IsNullOrWhiteSpace(term))
        {
            var needle = term.Trim();

            filtered = filtered.Where(item =>
                (item.Patient?.User?.FullName ?? item.Patient?.Name ?? string.Empty).Contains(needle, StringComparison.OrdinalIgnoreCase)
                || (item.Patient?.PhoneNumber ?? string.Empty).Contains(needle, StringComparison.OrdinalIgnoreCase)
                || (item.Slot?.ClinicDoctor?.Doctor?.User?.FullName ?? string.Empty).Contains(needle, StringComparison.OrdinalIgnoreCase));
        }

        return response.GetSuccessResponse(filtered.Select(MapToDto).ToList(), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<ClinicPatientDto>>> GetClinicPatients(string? term = null)
    {
        var response = new ResponseDto<List<ClinicPatientDto>>();

        var staff = await GetCurrentStaff();

        if (staff == null)
            return response.GetErrorResponse("Clinic admin was not found for the current user.");

        var appointments = await UnitOfWork.AppointmentRepository.GetByClinicId(staff.ClinicId);

        var now = ClinicClock.Now;

        var patients = appointments
            .Where(appointment => appointment.Patient != null)
            .GroupBy(appointment => appointment.PatientId)
            .Select(group => new ClinicPatientDto
            {
                PatientId = group.Key,
                PatientName = DisplayName(group.First().Patient?.User?.FullName ?? group.First().Patient?.Name),
                PhoneNumber = group.First().Patient?.User?.PhoneNumber ?? group.First().Patient?.PhoneNumber,
                Gender = GenderName(group.First().Patient?.GenderId),
                VisitsCount = group.Count(appointment => appointment.StartAt < now
                                                      && appointment.AppointmentStatusId != (int)AppointmentStatus.Cancelled),
                LastVisitAt = group
                    .Where(appointment => appointment.StartAt < now
                                          && appointment.AppointmentStatusId != (int)AppointmentStatus.Cancelled)
                    .Select(appointment => (DateTime?)appointment.StartAt)
                    .Max(),
                NextVisitAt = group
                    .Where(appointment => appointment.StartAt >= now
                                          && appointment.AppointmentStatusId == (int)AppointmentStatus.Confirmed)
                    .Select(appointment => (DateTime?)appointment.StartAt)
                    .Min()
            })
            .OrderBy(patient => patient.PatientName)
            .ToList();

        if (!string.IsNullOrWhiteSpace(term))
        {
            var needle = term.Trim();

            patients = patients
                .Where(patient => patient.PatientName.Contains(needle, StringComparison.OrdinalIgnoreCase)
                                  || (patient.PhoneNumber ?? string.Empty).Contains(needle, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return response.GetSuccessResponse(patients, Localization.GeneralSuccess);
    }

    /// <summary>
    /// Booking-desk lookup by exact phone number only, so a clinic admin can
    /// find one specific patient without browsing everyone else's patients.
    /// Matches registered patients by account phone and walk-in patients by
    /// the phone stored on their record.
    /// </summary>
    public async Task<ResponseDto<ClinicPatientDto?>> FindPatientByPhone(string phone)
    {
        var response = new ResponseDto<ClinicPatientDto?>();

        var staff = await GetCurrentStaff();

        if (staff == null)
            return response.GetErrorResponse("Clinic admin was not found for the current user.");

        var normalized = NormalizePhone(phone);

        if (normalized.Length < 6)
            return response.GetErrorResponse("Enter the patient's full phone number.");

        var patients = await UnitOfWork.PatientRepository.GetPatients("User");

        var match = patients
            .Where(patient => patient.DeleteStatusId == NotDeleted)
            .FirstOrDefault(patient => NormalizePhone(patient.User?.PhoneNumber) == normalized
                                       || NormalizePhone(patient.PhoneNumber) == normalized);

        var dto = match == null
            ? null
            : new ClinicPatientDto
            {
                PatientId = match.PatientId,
                PatientName = DisplayName(match.User?.FullName ?? match.Name),
                PhoneNumber = match.User?.PhoneNumber ?? match.PhoneNumber,
                Gender = GenderName(match.GenderId)
            };

        return response.GetSuccessResponse(dto, Localization.GeneralSuccess);
    }

    /// <summary>
    /// Registers a walk-in patient who has no account. Only a name and a phone
    /// are stored; the patient can claim a full account later by registering.
    /// </summary>
    public async Task<ResponseDto<ClinicPatientDto>> CreateWalkInPatient(CreateWalkInPatientDto request)
    {
        var response = new ResponseDto<ClinicPatientDto>();

        var staff = await GetCurrentStaff();

        if (staff == null)
            return response.GetErrorResponse("Clinic admin was not found for the current user.");

        var name = (request.Name ?? string.Empty).Trim();

        if (name.Length < 2 || name.Length > 200)
            return response.GetErrorResponse("Enter the patient's name.");

        var phone = NormalizePhone(request.Phone);

        if (!System.Text.RegularExpressions.Regex.IsMatch((request.Phone ?? string.Empty).Trim(), @"^\+?[0-9\s\-().]+$"))
            return response.GetErrorResponse("Enter a valid phone number.");

        if (phone.Length < 6 || phone.Length > 15)
            return response.GetErrorResponse("Enter a valid phone number.");

        var patients = await UnitOfWork.PatientRepository.GetPatients("User");

        var existing = patients
            .Where(patient => patient.DeleteStatusId == NotDeleted)
            .FirstOrDefault(patient => NormalizePhone(patient.User?.PhoneNumber) == phone
                                       || NormalizePhone(patient.PhoneNumber) == phone);

        if (existing != null)
            return response.GetErrorResponse("A patient with this phone already exists. Look them up with the phone number to book.");

        var gender = request.GenderId is "1" or "2" or "3" ? request.GenderId : null;

        var patient = new Patient
        {
            UserId = null,
            Name = name,
            PhoneNumber = phone,
            GenderId = gender,
            CreatorUserId = CurrentUser.UserId,
            CreationTime = DateTime.Now,
            LastModificationTime = DateTime.Now
        };

        await UnitOfWork.PatientRepository.CreateAsync(patient);
        await UnitOfWork.Commit();

        return response.GetSuccessResponse(new ClinicPatientDto
        {
            PatientId = patient.PatientId,
            PatientName = name,
            PhoneNumber = phone,
            Gender = GenderName(gender)
        }, "Walk-in patient registered.");
    }

    private static string NormalizePhone(string? phone) =>
        new((phone ?? string.Empty).Where(char.IsDigit).ToArray());

    public async Task<ResponseDto<List<ClinicSlotDto>>> GetBookableSlots(int? doctorId = null, DateTime? date = null)
    {
        var response = new ResponseDto<List<ClinicSlotDto>>();

        var staff = await GetCurrentStaff();

        if (staff == null)
            return response.GetErrorResponse("Clinic admin was not found for the current user.");

        var day = (date ?? ClinicClock.Today).Date;
        var dayEnd = day.AddDays(1);

        if (doctorId.HasValue && await IsDoctorOnLeave(doctorId.Value, day))
            return response.GetSuccessResponse(new List<ClinicSlotDto>(), "This doctor is off on that day.");

        var slots = await UnitOfWork.SlotRepository.GetAvailableByClinicId(staff.ClinicId, day);

        var filtered = slots.Where(slot => slot.SlotDateTime < dayEnd);

        if (doctorId.HasValue)
            filtered = filtered.Where(slot => slot.ClinicDoctor?.DoctorId == doctorId.Value);

        var result = filtered
            .OrderBy(slot => slot.SlotDateTime)
            .Take(200)
            .Select(slot => new ClinicSlotDto
            {
                SlotId = slot.SlotId,
                DoctorId = slot.ClinicDoctor?.DoctorId ?? 0,
                DoctorName = DisplayName(slot.ClinicDoctor?.Doctor?.User?.FullName),
                SpecializationName = SpecializationName(slot.ClinicDoctor?.Doctor?.Specialization),
                StartAt = slot.SlotDateTime,
                DurationMinutes = slot.ClinicDoctor?.ConsultationDurationMinutes ?? 30
            })
            .ToList();

        return response.GetSuccessResponse(result, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<AppointmentDto>> BookAppointment(BookClinicAppointmentRequestDto request)
    {
        var response = new ResponseDto<AppointmentDto>();

        if (request == null || request.PatientId <= default(int) || request.SlotId <= default(int))
            return response.GetErrorResponse("Choose a patient and a free slot.");

        var staff = await GetCurrentStaff();

        if (staff == null)
            return response.GetErrorResponse("Clinic admin was not found for the current user.");

        var slot = await UnitOfWork.SlotRepository.FirstOrDefaultAsync(
            item => item.SlotId == request.SlotId && item.DeleteStatusId == NotDeleted,
            "ClinicDoctor.Doctor.User,ClinicDoctor.Doctor.Specialization,ClinicDoctor.Clinic");

        if (slot == null)
            return response.GetErrorResponse("This slot was not found.");

        if (slot.ClinicDoctor?.ClinicId != staff.ClinicId)
            return response.GetErrorResponse("This slot belongs to another clinic.");

        if (!slot.IsAvailable)
            return response.GetErrorResponse("This slot is already booked.");

        var patient = await UnitOfWork.PatientRepository.GetPatient(request.PatientId);

        if (patient == null)
            return response.GetErrorResponse("This patient was not found.");

        var duration = slot.ClinicDoctor?.ConsultationDurationMinutes ?? 30;
        var newStart = slot.SlotDateTime;
        var newEnd = newStart.AddMinutes(duration <= 0 ? 30 : duration);

        if (await IsDoctorOnLeave(slot.ClinicDoctor?.DoctorId ?? 0, newStart.Date))
            return response.GetErrorResponse("This doctor is off on that day. Pick another date.");

        var clash = await UnitOfWork.AppointmentRepository.GetWhereAsync(
            item => item.PatientId == patient.PatientId
                    && item.StartAt < newEnd
                    && newStart < item.EndAt
                    && item.AppointmentStatusId != (int)AppointmentStatus.Cancelled
                    && item.DeleteStatusId == NotDeleted);

        if (clash.Count > 0)
            return response.GetErrorResponse("This patient already has an appointment that overlaps this time. Pick a slot that starts after it ends.");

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

            await UnitOfWork.Commit();

            var when = appointment.StartAt.ToString("ddd d MMM, hh:mm tt");
            var doctorName = DisplayName(slot.ClinicDoctor?.Doctor?.User?.FullName);

            await _notifications.PublishAsync(
                patient.UserId,
                "Appointment booked",
                $"{doctorName} · {when} · {ClinicName(slot.ClinicDoctor?.Clinic)}",
                "/Patient/Appointments",
                "calendar-check",
                "blue",
                "appointment");

            await _notifications.PublishAsync(
                slot.ClinicDoctor?.Doctor?.UserId,
                "New booking at the clinic",
                $"{DisplayName(patient.User?.FullName)} · {when}",
                "/Doctor/Appointments",
                "calendar-plus",
                "violet",
                "appointment");

            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Booking slot {SlotId} for patient {PatientId} failed", slot.SlotId, patient.PatientId);

            return response.GetErrorResponse("The appointment could not be booked. Please try again.");
        }

        appointment.Patient = patient;
        appointment.Slot = slot;

        return response.GetSuccessResponse(MapToDto(appointment), "The appointment was booked.");
    }

    public async Task<ResponseDto<bool>> CancelAppointment(int appointmentId, string? reason = null)
    {
        var response = new ResponseDto<bool>();

        if (appointmentId <= default(int))
            return response.GetErrorResponse(Localization.InvalidData);

        var staff = await GetCurrentStaff();

        if (staff == null)
            return response.GetErrorResponse("Clinic admin was not found for the current user.");

        var appointment = await UnitOfWork.AppointmentRepository.GetAppointment(appointmentId);

        if (appointment == null)
            return response.GetErrorResponse("This appointment was not found.");

        if (appointment.Slot?.ClinicDoctor?.ClinicId != staff.ClinicId)
            return response.GetErrorResponse("This appointment belongs to another clinic.");

        if (appointment.AppointmentStatusId == (int)AppointmentStatus.Cancelled)
            return response.GetErrorResponse("This appointment is already cancelled.");

        if (appointment.AppointmentStatusId == (int)AppointmentStatus.Completed)
            return response.GetErrorResponse("A completed visit cannot be cancelled.");

        var userId = CurrentUser.UserId;

        appointment.AppointmentStatusId = (int)AppointmentStatus.Cancelled;
        appointment.CancelledAtUtc = DateTime.UtcNow;
        appointment.CancellationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        appointment.LastModificationTime = DateTime.UtcNow;
        appointment.LastModifierUserId = userId;

        UnitOfWork.AppointmentRepository.Update(appointment);

        var slot = await UnitOfWork.SlotRepository.FirstOrDefaultAsync(item => item.SlotId == appointment.SlotId);

        // Only a slot that has not happened yet goes back to the pool.
        if (slot != null && slot.SlotDateTime > ClinicClock.Now)
        {
            slot.IsAvailable = true;

            UnitOfWork.SlotRepository.Update(slot);
        }

        try
        {
            await _notifications.PublishAsync(
                appointment.Patient?.UserId,
                "Appointment cancelled",
                $"{appointment.StartAt:ddd d MMM, hh:mm tt} was cancelled by the clinic",
                "/Patient/Appointments",
                "calendar",
                "orange",
                "appointment");

            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Cancelling appointment {AppointmentId} failed", appointmentId);

            return response.GetErrorResponse("The appointment could not be cancelled. Please try again.");
        }

        return response.GetSuccessResponse(true, "The appointment was cancelled.");
    }

    /// <summary>Marks a visit at this clinic Completed or No Show, for the desk
    /// that saw the patient. Only the clinic's own appointments qualify.</summary>
    public async Task<ResponseDto<bool>> UpdateAppointmentStatus(int appointmentId, int statusId)
    {
        var response = new ResponseDto<bool>();

        if (appointmentId <= default(int))
            return response.GetErrorResponse(Localization.InvalidData);

        if (statusId != (int)AppointmentStatus.Completed && statusId != (int)AppointmentStatus.NoShow)
            return response.GetErrorResponse("Choose Completed or No Show.");

        var staff = await GetCurrentStaff();

        if (staff == null)
            return response.GetErrorResponse("Clinic admin was not found for the current user.");

        var appointment = await UnitOfWork.AppointmentRepository.GetAppointment(appointmentId);

        if (appointment == null || appointment.Slot?.ClinicDoctor?.ClinicId != staff.ClinicId)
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

    private async Task<ClinicStaff?> GetCurrentStaff()
    {
        var userId = CurrentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId))
            return null;

        var staff = await UnitOfWork.ClinicStaffRepository.GetWhereAsync(
            item => item.UserId == userId && item.DeleteStatusId == NotDeleted,
            "Clinic");

        return staff.FirstOrDefault();
    }

    private static IEnumerable<Appointment> ApplyScope(IEnumerable<Appointment> appointments, string? scope)
    {
        var today = ClinicClock.Today;
        var tomorrow = today.AddDays(1);
        var now = ClinicClock.Now;

        return (scope ?? "all").ToLowerInvariant() switch
        {
            "today" => appointments
                .Where(item => item.StartAt >= today && item.StartAt < tomorrow)
                .OrderBy(item => item.StartAt),
            "upcoming" => appointments
                .Where(item => item.StartAt >= now)
                .OrderBy(item => item.StartAt),
            "past" => appointments
                .Where(item => item.StartAt < now)
                .OrderByDescending(item => item.StartAt),
            _ => appointments.OrderByDescending(item => item.StartAt)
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

        return string.IsNullOrWhiteSpace(specialization.EnName) ? specialization.ArName : specialization.EnName;
    }

    private static string ClinicName(Clinic? clinic)
    {
        if (clinic == null)
            return string.Empty;

        return string.IsNullOrWhiteSpace(clinic.EnName) ? clinic.ArName : clinic.EnName;
    }
}
