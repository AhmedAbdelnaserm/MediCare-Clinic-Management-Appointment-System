using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.DoctorTimeOffDto;
using MediCare.Application.BackEnd.Localization;
using MediCare.Common.Dto;
using MediCare.Common.Enum;
using MediCare.Common.Interface;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IUnitOfWork;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.Extensions.Logging;

namespace MediCare.Application.BackEnd.AppService;

/// <summary>
/// Doctor time off, managed by the clinic admin. Creating a leave cancels the
/// doctor's future bookings inside it (patients are notified in-app; the MVC
/// layer sends the emails) and soft deletes the free slots of those days, so
/// nothing on a leave day stays bookable. Slot generation also skips leave days.
/// </summary>
public class DoctorTimeOffAppService : BaseAppService, IDoctorTimeOffAppService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;
    private const int Deleted = (int)DeleteStatusEnum.Deleted;
    private const int MaxLeaveDays = 62;

    private readonly INotificationPublisher _notifications;

    public DoctorTimeOffAppService(
        IMapper mapper,
        ILocalizationService localization,
        ILogger<DoctorTimeOffAppService> logger,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        INotificationPublisher notifications)
        : base(mapper, localization, logger, unitOfWork, currentUser)
    {
        _notifications = notifications;
    }

    public async Task<ResponseDto<List<DoctorTimeOffDto>>> GetMyClinicTimeOff()
    {
        var response = new ResponseDto<List<DoctorTimeOffDto>>();

        var scope = await GetClinicDoctors();

        if (scope.Error != null)
            return response.GetErrorResponse(scope.Error);

        var result = new List<DoctorTimeOffDto>();

        foreach (var clinicDoctor in scope.Doctors)
        {
            var leaves = await UnitOfWork.DoctorTimeOffRepository.GetByDoctorId(clinicDoctor.DoctorId);

            result.AddRange(leaves.Select(leave => Map(leave, clinicDoctor)));
        }

        result = result
            .OrderByDescending(item => item.StartDate)
            .ToList();

        return response.GetSuccessResponse(result, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<DoctorTimeOffResultDto>> Create(CreateDoctorTimeOffRequestDto request)
    {
        var response = new ResponseDto<DoctorTimeOffResultDto>();

        if (request == null || request.DoctorId <= default(int))
            return response.GetErrorResponse("Choose a doctor.");

        var start = request.StartDate.Date;
        var end = request.EndDate.Date;

        if (end < start)
            return response.GetErrorResponse("The last day cannot be before the first day.");

        if (start < DateTime.Today)
            return response.GetErrorResponse("Time off cannot start in the past.");

        if ((end - start).TotalDays + 1 > MaxLeaveDays)
            return response.GetErrorResponse($"One leave can cover at most {MaxLeaveDays} days.");

        var scope = await GetClinicDoctors();

        if (scope.Error != null)
            return response.GetErrorResponse(scope.Error);

        var clinicDoctor = scope.Doctors.FirstOrDefault(item => item.DoctorId == request.DoctorId);

        if (clinicDoctor == null)
            return response.GetErrorResponse("This doctor is not part of your clinic.");

        var overlapping = await UnitOfWork.DoctorTimeOffRepository.GetCovering(request.DoctorId, start, end);

        if (overlapping.Count > 0)
            return response.GetErrorResponse("This doctor already has time off that overlaps these days.");

        var userId = CurrentUser.UserId;
        var now = DateTime.Now;
        var endExclusive = end.AddDays(1);

        var leave = new DoctorTimeOff
        {
            DoctorId = request.DoctorId,
            StartDate = start,
            EndDate = end,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
            CreationTime = DateTime.UtcNow,
            CreatorUserId = userId,
            DeleteStatusId = NotDeleted
        };

        var result = new DoctorTimeOffResultDto
        {
            TimeOff = Map(leave, clinicDoctor)
        };

        await using var transaction = UnitOfWork.ClinicDoctorRepository.BeginTransaction();

        try
        {
            await UnitOfWork.DoctorTimeOffRepository.CreateAsync(leave);

            // Every future confirmed booking inside the leave is cancelled and
            // its patient is told in-app; emails go out from the MVC layer.
            var bookings = await UnitOfWork.AppointmentRepository.GetWhereAsync(
                item => item.Slot.ClinicDoctor.DoctorId == request.DoctorId
                        && item.StartAt >= start
                        && item.StartAt >= now
                        && item.StartAt < endExclusive
                        && item.AppointmentStatusId == (int)AppointmentStatus.Confirmed
                        && item.DeleteStatusId == NotDeleted,
                "Slot,Patient.User");

            var doctorName = DisplayName(clinicDoctor.Doctor?.User?.FullName);

            foreach (var booking in bookings)
            {
                booking.AppointmentStatusId = (int)AppointmentStatus.Cancelled;
                booking.CancelledAtUtc = DateTime.UtcNow;
                booking.CancellationReason = string.IsNullOrWhiteSpace(leave.Reason)
                    ? "The doctor is off on this day."
                    : $"The doctor is off on this day ({leave.Reason}).";
                booking.LastModificationTime = DateTime.UtcNow;
                booking.LastModifierUserId = userId;

                if (booking.Slot != null && booking.Slot.SlotDateTime > now)
                    booking.Slot.IsAvailable = true;

                UnitOfWork.AppointmentRepository.Update(booking);

                var when = booking.StartAt.ToString("ddd d MMM, hh:mm tt");

                await _notifications.PublishAsync(
                    booking.Patient?.UserId,
                    "Appointment cancelled",
                    $"Your visit with {doctorName} on {when} was cancelled: the doctor is off. Please book another day.",
                    "/Patient/Appointments",
                    "calendar-x",
                    "red",
                    "appointment");

                result.CancelledAppointments.Add(new CancelledBookingDto
                {
                    AppointmentId = booking.AppointmentId,
                    PatientName = DisplayName(booking.Patient?.User?.FullName ?? booking.Patient?.Name),
                    StartAt = booking.StartAt
                });
            }

            // Free future slots on leave days disappear right away, without
            // waiting for the next slot generation run.
            var freeSlots = await UnitOfWork.SlotRepository.GetWhereAsync(
                slot => slot.ClinicDoctor.DoctorId == request.DoctorId
                        && slot.SlotDateTime >= start
                        && slot.SlotDateTime >= now
                        && slot.SlotDateTime < endExclusive
                        && slot.IsAvailable
                        && slot.DeleteStatusId == NotDeleted,
                "Appointments");

            foreach (var slot in freeSlots)
            {
                var stillBooked = slot.Appointments?.Any(item =>
                    item.AppointmentStatusId != (int)AppointmentStatus.Cancelled
                    && item.DeleteStatusId == NotDeleted) == true;

                if (stillBooked)
                    continue;

                slot.IsAvailable = false;
                slot.DeleteStatusId = Deleted;
                slot.LastModificationTime = DateTime.UtcNow;
                slot.LastModifierUserId = userId;

                UnitOfWork.SlotRepository.Update(slot);
                result.RemovedSlots++;
            }

            await _notifications.PublishAsync(
                clinicDoctor.Doctor?.UserId,
                "Time off saved",
                $"{start:ddd d MMM} - {end:ddd d MMM} · {result.CancelledAppointments.Count} booking(s) cancelled",
                "/Doctor/Schedule",
                "calendar-x",
                "blue",
                "schedule");

            await UnitOfWork.Commit();

            await transaction.CommitAsync();
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync();

            Logger.LogError(exception, "Saving time off for doctor {DoctorId} failed", request.DoctorId);

            return response.GetErrorResponse(Localization.GeneralError);
        }

        var message = result.CancelledAppointments.Count == 0
            ? "Time off saved."
            : $"Time off saved. {result.CancelledAppointments.Count} existing booking(s) were cancelled and the patients notified.";

        return response.GetSuccessResponse(result, message);
    }

    public async Task<ResponseDto<bool>> Delete(int doctorTimeOffId)
    {
        var response = new ResponseDto<bool>();

        var leave = await UnitOfWork.DoctorTimeOffRepository.FirstOrDefaultAsync(
            item => item.DoctorTimeOffId == doctorTimeOffId && item.DeleteStatusId == NotDeleted,
            "Doctor.User");

        if (leave == null)
            return response.GetErrorResponse("This time off was not found.");

        var scope = await GetClinicDoctors();

        if (scope.Error != null)
            return response.GetErrorResponse(scope.Error);

        if (scope.Doctors.All(item => item.DoctorId != leave.DoctorId))
            return response.GetErrorResponse("This doctor is not part of your clinic.");

        leave.DeleteStatusId = Deleted;
        leave.LastModificationTime = DateTime.UtcNow;
        leave.LastModifierUserId = CurrentUser.UserId;

        UnitOfWork.DoctorTimeOffRepository.Update(leave);

        await UnitOfWork.Commit();

        return response.GetSuccessResponse(true,
            "Time off removed. Run slot generation to open slots on those days again.");
    }

    /// <summary>The clinic doctors of the signed in clinic admin.</summary>
    private async Task<(List<ClinicDoctor> Doctors, string? Error)> GetClinicDoctors()
    {
        var userId = CurrentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId))
            return (new List<ClinicDoctor>(), Localization.InvalidData);

        var staff = await UnitOfWork.ClinicStaffRepository.GetWhereAsync(
            item => item.UserId == userId && item.DeleteStatusId == NotDeleted);

        var currentStaff = staff.FirstOrDefault();

        if (currentStaff == null)
            return (new List<ClinicDoctor>(), "Clinic admin was not found for the current user.");

        var clinicDoctors = await UnitOfWork.ClinicDoctorRepository.GetByClinicId(
            currentStaff.ClinicId,
            "Doctor.User,Doctor.Specialization");

        if (clinicDoctors.Count == 0)
            return (clinicDoctors, "No doctors are assigned to your clinic yet.");

        return (clinicDoctors, null);
    }

    private static DoctorTimeOffDto Map(DoctorTimeOff leave, ClinicDoctor clinicDoctor)
    {
        return new DoctorTimeOffDto
        {
            DoctorTimeOffId = leave.DoctorTimeOffId,
            DoctorId = leave.DoctorId,
            DoctorName = DisplayName(clinicDoctor.Doctor?.User?.FullName),
            SpecializationName = clinicDoctor.Doctor?.Specialization?.EnName ?? string.Empty,
            StartDate = leave.StartDate,
            EndDate = leave.EndDate,
            Reason = leave.Reason
        };
    }

    private static string DisplayName(string? fullName)
        => string.IsNullOrWhiteSpace(fullName) ? "Doctor" : fullName.Trim();
}
