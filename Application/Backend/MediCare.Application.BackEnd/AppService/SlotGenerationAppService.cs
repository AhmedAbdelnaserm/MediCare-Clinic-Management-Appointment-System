using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.SlotDto;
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
/// Turns working hours into bookable slots. The only table it writes is Slots:
/// new rows for the times the working hours describe, soft deleted rows for
/// times that no longer fit the schedule, and a restore for a soft deleted row
/// that fits again. Slots that already have appointments are never touched.
/// </summary>
public class SlotGenerationAppService : BaseAppService, ISlotGenerationAppService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;
    private const int Deleted = (int)DeleteStatusEnum.Deleted;

    private const int MinDays = 1;
    private const int MaxDays = 60;
    private const int MaxStartOffsetDays = 30;
    private const int MaxSlotsPerRequest = 5000;

    private const string ScopeIncludes =
        "Clinic,Doctor.User,Doctor.Specialization,WorkingHours";

    public SlotGenerationAppService(
        IMapper mapper,
        ILocalizationService localization,
        ILogger<SlotGenerationAppService> logger,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
        : base(mapper, localization, logger, unitOfWork, currentUser)
    {
    }

    public async Task<ResponseDto<List<ClinicDoctorSlotOverviewDto>>> GetOverview(int days = 14)
    {
        var response = new ResponseDto<List<ClinicDoctorSlotOverviewDto>>();

        var scope = await ResolveScopeAsync(null);

        if (scope.Error != null)
            return response.GetErrorResponse(scope.Error);

        var now = ClinicClock.Now;
        var until = now.Date.AddDays(ClampDays(days));

        var result = new List<ClinicDoctorSlotOverviewDto>();

        foreach (var clinicDoctor in scope.Doctors)
        {
            var slots = await UnitOfWork.SlotRepository.GetByClinicDoctorId(clinicDoctor.ClinicDoctorId, now);

            var open = slots
                .Where(slot => slot.SlotDateTime >= now
                               && slot.SlotDateTime < until
                               && slot.DeleteStatusId == NotDeleted
                               && slot.IsAvailable)
                .OrderBy(slot => slot.SlotDateTime)
                .ToList();

            result.Add(new ClinicDoctorSlotOverviewDto
            {
                ClinicDoctorId = clinicDoctor.ClinicDoctorId,
                DoctorName = DisplayName(clinicDoctor.Doctor?.User?.FullName),
                SpecializationName = clinicDoctor.Doctor?.Specialization?.EnName ?? string.Empty,
                ClinicName = clinicDoctor.Clinic?.EnName ?? string.Empty,
                ConsultationDurationMinutes = clinicDoctor.ConsultationDurationMinutes,
                WorkingDays = DescribeWorkingDays(clinicDoctor.WorkingHours),
                AvailableSlots = open.Count,
                NextAvailableAt = open.FirstOrDefault()?.SlotDateTime
            });
        }

        return response.GetSuccessResponse(result, Localization.GeneralSuccess);
    }

    public Task<ResponseDto<SlotGenerationResultDto>> Preview(GenerateSlotsRequestDto request)
        => RunAsync(request, apply: false);

    public Task<ResponseDto<SlotGenerationResultDto>> Generate(GenerateSlotsRequestDto request)
        => RunAsync(request, apply: true);

    private async Task<ResponseDto<SlotGenerationResultDto>> RunAsync(GenerateSlotsRequestDto request, bool apply)
    {
        var response = new ResponseDto<SlotGenerationResultDto>();

        if (request == null)
            return response.GetErrorResponse(Localization.InvalidRequest);

        if (request.Days < MinDays || request.Days > MaxDays)
            return response.GetErrorResponse($"Choose between {MinDays} and {MaxDays} days.");

        var scope = await ResolveScopeAsync(request.ClinicDoctorId);

        if (scope.Error != null)
            return response.GetErrorResponse(scope.Error);

        var now = ClinicClock.Now;
        var from = (request.DateFrom?.Date ?? now.Date);

        if (from < now.Date)
            from = now.Date;

        if (from > now.Date.AddDays(MaxStartOffsetDays))
            return response.GetErrorResponse($"Start date cannot be more than {MaxStartOffsetDays} days ahead.");

        var to = from.AddDays(request.Days);

        var result = new SlotGenerationResultDto
        {
            From = from,
            To = to,
            Applied = apply
        };

        var pendingCreate = new List<Slot>();
        var pendingUpdate = new List<Slot>();

        foreach (var clinicDoctor in scope.Doctors)
        {
            var plan = await PlanAsync(clinicDoctor, from, to, now);

            if (plan.Warning != null)
            {
                result.Doctors.Add(new SlotGenerationDoctorDto
                {
                    ClinicDoctorId = clinicDoctor.ClinicDoctorId,
                    DoctorName = DisplayName(clinicDoctor.Doctor?.User?.FullName),
                    ClinicName = clinicDoctor.Clinic?.EnName ?? string.Empty,
                    ConsultationDurationMinutes = clinicDoctor.ConsultationDurationMinutes,
                    Warning = plan.Warning
                });

                continue;
            }

            result.Doctors.Add(plan.Doctor);

            pendingCreate.AddRange(plan.ToCreate);
            pendingUpdate.AddRange(plan.ToUpdate);
        }

        if (pendingCreate.Count + pendingUpdate.Count > MaxSlotsPerRequest)
            return response.GetErrorResponse("That range needs too many slots at once. Generate a shorter range.");

        if (!apply)
            return response.GetSuccessResponse(result, "Preview only. Nothing was saved.");

        await using var transaction = UnitOfWork.ClinicDoctorRepository.BeginTransaction();

        try
        {
            if (pendingUpdate.Count > 0)
                UnitOfWork.SlotRepository.UpdateList(pendingUpdate);

            if (pendingCreate.Count > 0)
                await UnitOfWork.SlotRepository.CreateListAsync(pendingCreate);

            await UnitOfWork.Commit();

            await transaction.CommitAsync();

            return response.GetSuccessResponse(result, result.Summary);
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync();

            Logger.LogError(exception, "Slot generation from {From} to {To} failed.", from, to);

            return response.GetErrorResponse(Localization.GeneralError);
        }
    }

    /// <summary>
    /// Works out the slots of one clinic doctor for the range. Nothing is saved
    /// here; the caller decides whether to write the plan.
    /// </summary>
    private async Task<SlotPlan> PlanAsync(ClinicDoctor clinicDoctor, DateTime from, DateTime to, DateTime now)
    {
        var doctor = new SlotGenerationDoctorDto
        {
            ClinicDoctorId = clinicDoctor.ClinicDoctorId,
            DoctorName = DisplayName(clinicDoctor.Doctor?.User?.FullName),
            ClinicName = clinicDoctor.Clinic?.EnName ?? string.Empty,
            ConsultationDurationMinutes = clinicDoctor.ConsultationDurationMinutes
        };

        var plan = new SlotPlan { Doctor = doctor };

        if (clinicDoctor.ConsultationDurationMinutes <= 0)
        {
            plan.Warning = "Consultation duration is not set.";
            return plan;
        }

        var workingHours = (clinicDoctor.WorkingHours ?? new List<WorkingHour>())
            .Where(hour => hour.DeleteStatusId == NotDeleted)
            .ToList();

        if (workingHours.Count == 0)
        {
            workingHours = await UnitOfWork.WorkingHourRepository.GetByClinicDoctorId(clinicDoctor.ClinicDoctorId);

            workingHours = workingHours.Where(hour => hour.DeleteStatusId == NotDeleted).ToList();
        }

        if (workingHours.Count == 0)
        {
            plan.Warning = "No working hours saved for this doctor.";
            return plan;
        }

        // Days the doctor is off never produce slots. Unbooked slots that
        // already exist on those days fall out of "requested" below and get
        // soft deleted by the reconciliation; booked ones stay untouched.
        var leaveRanges = await UnitOfWork.DoctorTimeOffRepository
            .GetCovering(clinicDoctor.DoctorId, from, to);

        // Times the working hours ask for, in order.
        var requested = new SortedSet<DateTime>();

        for (var date = from; date < to; date = date.AddDays(1))
        {
            if (leaveRanges.Any(leave => leave.StartDate.Date <= date.Date && date.Date <= leave.EndDate.Date))
                continue;

            foreach (var hour in workingHours.Where(hour => hour.DayOfWeek == date.DayOfWeek))
            {
                var slotStart = date.Add(hour.StartTime.ToTimeSpan());
                var workingEnd = date.Add(hour.EndTime.ToTimeSpan());

                while (slotStart.AddMinutes(clinicDoctor.ConsultationDurationMinutes) <= workingEnd)
                {
                    if (slotStart >= now)
                        requested.Add(slotStart);

                    slotStart = slotStart.AddMinutes(clinicDoctor.ConsultationDurationMinutes);
                }
            }
        }

        // Every slot of the range, including soft deleted ones and the ones
        // that already carry an appointment.
        // Only the future part of the range is reconciled; past slots are left alone.
        var existing = (await UnitOfWork.SlotRepository.GetByClinicDoctorId(clinicDoctor.ClinicDoctorId, from))
            .Where(slot => slot.SlotDateTime >= now && slot.SlotDateTime < to)
            .ToList();

        var availableNow = existing.Count(slot => slot.IsAvailable && slot.DeleteStatusId == NotDeleted);

        foreach (var slot in existing)
        {
            // A booked slot belongs to its appointment, whatever the schedule says now.
            if (slot.Appointments != null && slot.Appointments.Count > 0)
            {
                requested.Remove(slot.SlotDateTime);
                doctor.Kept++;
                continue;
            }

            if (requested.Remove(slot.SlotDateTime))
            {
                if (slot.DeleteStatusId == Deleted)
                {
                    slot.DeleteStatusId = NotDeleted;
                    slot.IsAvailable = true;
                    slot.LastModifierUserId = CurrentUser.UserId;
                    slot.LastModificationTime = DateTime.UtcNow;

                    plan.ToUpdate.Add(slot);
                    doctor.Restored++;
                }
                else
                {
                    doctor.Kept++;
                }

                continue;
            }

            // No longer part of the schedule.
            if (slot.IsAvailable)
                availableNow--;

            slot.IsAvailable = false;
            slot.DeleteStatusId = Deleted;
            slot.LastModifierUserId = CurrentUser.UserId;
            slot.LastModificationTime = DateTime.UtcNow;

            plan.ToUpdate.Add(slot);
            doctor.Removed++;
        }

        foreach (var slotDateTime in requested)
        {
            plan.ToCreate.Add(new Slot
            {
                ClinicDoctorId = clinicDoctor.ClinicDoctorId,
                SlotDateTime = slotDateTime,
                IsAvailable = true,
                DeleteStatusId = NotDeleted,
                CreationTime = DateTime.UtcNow,
                CreatorUserId = CurrentUser.UserId
            });
        }

        doctor.Created = plan.ToCreate.Count;
        doctor.AvailableAfter = availableNow + doctor.Created + doctor.Restored;

        return plan;
    }

    /// <summary>
    /// Who the signed in user may generate slots for: the doctors of their own
    /// clinic when they are a clinic admin, otherwise their own clinic doctor
    /// rows when they are a doctor.
    /// </summary>
    private async Task<(List<ClinicDoctor> Doctors, string? Error)> ResolveScopeAsync(int? clinicDoctorId)
    {
        var userId = CurrentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId))
            return (new List<ClinicDoctor>(), Localization.InvalidData);

        var staff = await UnitOfWork.ClinicStaffRepository.GetByUserId(userId);

        if (staff != null)
        {
            var clinicDoctors = await UnitOfWork.ClinicDoctorRepository.GetByClinicId(staff.ClinicId, ScopeIncludes);

            if (clinicDoctorId.HasValue)
                clinicDoctors = clinicDoctors
                    .Where(item => item.ClinicDoctorId == clinicDoctorId.Value)
                    .ToList();

            if (clinicDoctors.Count == 0)
                return (clinicDoctors, "This doctor is not part of your clinic.");

            return (clinicDoctors, null);
        }

        var doctors = await UnitOfWork.DoctorRepository.GetWhereAsync(
            doctor => doctor.UserId == userId && doctor.DeleteStatusId == NotDeleted,
            "User,Specialization");

        var currentDoctor = doctors.FirstOrDefault();

        if (currentDoctor == null)
            return (new List<ClinicDoctor>(), "No clinic admin or doctor profile was found for this account.");

        var rows = await UnitOfWork.ClinicDoctorRepository.GetWhereAsync(
            row => row.DoctorId == currentDoctor.DoctorId
                   && row.DeleteStatusId == NotDeleted,
            ScopeIncludes);

        if (clinicDoctorId.HasValue)
            rows = rows.Where(item => item.ClinicDoctorId == clinicDoctorId.Value).ToList();

        if (rows.Count == 0)
            return (rows, "You are not assigned to a clinic yet.");

        return (rows, null);
    }

    private static int ClampDays(int days)
        => days < MinDays ? MinDays : days > MaxDays ? MaxDays : days;

    private static string DescribeWorkingDays(IEnumerable<WorkingHour>? workingHours)
    {
        var days = (workingHours ?? Enumerable.Empty<WorkingHour>())
            .Where(hour => hour.DeleteStatusId == NotDeleted)
            .Select(hour => hour.DayOfWeek)
            .Distinct()
            .OrderBy(day => day)
            .Select(day => day.ToString()[..3])
            .ToList();

        return days.Count == 0 ? "No working hours" : string.Join(", ", days);
    }

    private static string DisplayName(string? fullName)
        => string.IsNullOrWhiteSpace(fullName) ? "Doctor" : fullName.Trim();

    private sealed class SlotPlan
    {
        public SlotGenerationDoctorDto Doctor { get; set; } = new();

        public List<Slot> ToCreate { get; } = new();

        public List<Slot> ToUpdate { get; } = new();

        public string? Warning { get; set; }
    }
}
