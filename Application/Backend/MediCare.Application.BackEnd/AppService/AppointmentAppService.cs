using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.AppointmentDto;
using MediCare.Application.BackEnd.Localization;
using MediCare.Common.Dto;
using MediCare.Common.Enum;
using MediCare.Common.Interface;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IUnitOfWork;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.Extensions.Logging;

namespace MediCare.Application.BackEnd.AppService;

public class AppointmentAppService : BaseAppService, IAppointmentAppService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    public AppointmentAppService(
        IMapper mapper,
        ILocalizationService localization,
        ILogger<AppointmentAppService> logger,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
        : base(mapper, localization, logger, unitOfWork, currentUser)
    {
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

    public async Task<ResponseDto<List<DoctorScheduleItemDto>>> GetMyDoctorSchedule()
    {
        var response = new ResponseDto<List<DoctorScheduleItemDto>>();

        var doctor = await GetCurrentDoctor();

        if (doctor == null)
            return response.GetErrorResponse("Doctor profile was not found for the current user.");

        var clinicDoctors = await UnitOfWork.ClinicDoctorRepository.GetWhereAsync(
            clinicDoctor => clinicDoctor.DoctorId == doctor.DoctorId
                            && clinicDoctor.DeleteStatusId == NotDeleted,
            "Clinic,WorkingHours");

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

        var now = DateTime.Now;
        var normalizedTerm = string.IsNullOrWhiteSpace(term) ? null : term.Trim().ToLowerInvariant();

        var result = appointments
            .GroupBy(appointment => appointment.PatientId)
            .Select(group =>
            {
                var patient = patients.FirstOrDefault(item => item.PatientId == group.Key);
                var name = DisplayName(patient?.User?.FullName);

                return new DoctorPatientDto
                {
                    PatientId = group.Key,
                    PatientName = name,
                    Gender = patient?.GenderId ?? string.Empty,
                    DateOfBirth = patient?.DateOfBirth,
                    AppointmentsCount = group.Count(),
                    LastVisitAt = group
                        .Where(appointment => appointment.StartAt < now)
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

        return await UnitOfWork.PatientRepository.GetByUserId(userId);
    }

    private static IEnumerable<Appointment> ApplyScope(IEnumerable<Appointment> appointments, string? scope)
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var now = DateTime.Now;

        return (scope ?? "all").ToLowerInvariant() switch
        {
            "today" => appointments
                .Where(appointment => appointment.StartAt >= today && appointment.StartAt < tomorrow)
                .OrderBy(appointment => appointment.StartAt),
            "upcoming" => appointments
                .Where(appointment => appointment.StartAt >= now)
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
