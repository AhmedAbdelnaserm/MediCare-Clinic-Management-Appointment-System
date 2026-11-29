using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.PatientDto;
using MediCare.Application.BackEnd.Localization;
using MediCare.Common.Dto;
using MediCare.Common.Enum;
using MediCare.Common.Interface;
using MediCare.Core.IRepository.IUnitOfWork;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.Extensions.Logging;

namespace MediCare.Application.BackEnd.AppService;

/// <summary>
/// The signed-in patient's own profile. Identity always comes from the
/// current user, never from the URL.
/// </summary>
public class PatientProfileAppService : BaseAppService, IPatientProfileAppService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    public PatientProfileAppService(
        IMapper mapper,
        ILocalizationService localization,
        ILogger<PatientProfileAppService> logger,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
        : base(mapper, localization, logger, unitOfWork, currentUser)
    {
    }

    public async Task<ResponseDto<PatientProfileDto>> GetMyProfile()
    {
        var response = new ResponseDto<PatientProfileDto>();

        var userId = CurrentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return response.GetErrorResponse("You need to sign in first.");
        }

        var patient = await UnitOfWork.PatientRepository.GetByUserId(userId, "User");
        if (patient == null || patient.DeleteStatusId != NotDeleted)
        {
            return response.GetErrorResponse("Patient profile not found.");
        }

        var appointments = await UnitOfWork.AppointmentRepository.GetWhereAsync(
            appointment => appointment.PatientId == patient.PatientId
                && appointment.DeleteStatusId == NotDeleted);
        var records = await UnitOfWork.MedicalRecordRepository.GetWhereAsync(
            record => record.PatientId == patient.PatientId
                && record.DeleteStatusId == NotDeleted);

        return response.GetSuccessResponse(new PatientProfileDto
        {
            FullName = patient.User?.FullName ?? string.Empty,
            Email = patient.User?.Email ?? string.Empty,
            Phone = patient.User?.PhoneNumber ?? string.Empty,
            DateOfBirth = patient.DateOfBirth?.ToString("d MMM yyyy"),
            Gender = int.TryParse(patient.GenderId, out var genderId) && Enum.IsDefined(typeof(GenderEnum), genderId)
                ? ((GenderEnum)genderId).ToString()
                : string.Empty,
            MedicalHistory = patient.MedicalHistory,
            Allergies = patient.Allergies,
            JoinedAt = patient.CreationTime,
            AppointmentCount = appointments.Count,
            RecordCount = records.Count
        }, Localization.GeneralSuccess);
    }
}
