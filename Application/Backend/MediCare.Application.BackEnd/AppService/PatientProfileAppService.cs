using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.PatientDto;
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

        return response.GetSuccessResponse(BuildProfileDto(patient, appointments.Count, records.Count), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<UpdatePatientProfileDto>> GetMyProfileForEdit()
    {
        var response = new ResponseDto<UpdatePatientProfileDto>();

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

        return response.GetSuccessResponse(new UpdatePatientProfileDto
        {
            FullName = patient.User?.FullName ?? patient.Name ?? string.Empty,
            Phone = patient.User?.PhoneNumber ?? patient.PhoneNumber ?? string.Empty,
            DateOfBirth = patient.DateOfBirth,
            GenderId = patient.GenderId,
            MedicalHistory = patient.MedicalHistory,
            Allergies = patient.Allergies
        }, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<PatientProfileDto>> UpdateMyProfile(UpdatePatientProfileDto request)
    {
        var response = new ResponseDto<PatientProfileDto>();

        var userId = CurrentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return response.GetErrorResponse("You need to sign in first.");
        }

        if (request == null)
        {
            return response.GetErrorResponse(Localization.InvalidData);
        }

        var name = (request.FullName ?? string.Empty).Trim();
        if (name.Length < 2 || name.Length > 200)
        {
            return response.GetErrorResponse("Enter your full name.");
        }

        var rawPhone = (request.Phone ?? string.Empty).Trim();
        var phone = new string(rawPhone.Where(char.IsDigit).ToArray());

        // Digits only, with spaces, dashes and brackets allowed; one leading + is kept.
        var phoneShapeOk = System.Text.RegularExpressions.Regex.IsMatch(rawPhone, @"^\+?[0-9\s\-().]+$");

        if (!phoneShapeOk || phone.Length < 6 || phone.Length > 15)
        {
            return response.GetErrorResponse("Enter a valid phone number.");
        }

        if (request.DateOfBirth.HasValue
            && (request.DateOfBirth.Value > DateOnly.FromDateTime(DateTime.Today)
                || request.DateOfBirth.Value.Year < 1900))
        {
            return response.GetErrorResponse("Enter a valid date of birth.");
        }

        var gender = request.GenderId is "1" or "2" or "3" ? request.GenderId : null;

        var medicalHistory = (request.MedicalHistory ?? string.Empty).Trim();
        if (medicalHistory.Length > 2000)
        {
            return response.GetErrorResponse("Medical history is too long.");
        }

        var allergies = (request.Allergies ?? string.Empty).Trim();
        if (allergies.Length > 2000)
        {
            return response.GetErrorResponse("Allergies text is too long.");
        }

        var patient = await UnitOfWork.PatientRepository.GetByUserId(userId, "User");
        if (patient == null || patient.DeleteStatusId != NotDeleted)
        {
            return response.GetErrorResponse("Patient profile not found.");
        }

        patient.DateOfBirth = request.DateOfBirth;
        patient.GenderId = gender;
        patient.MedicalHistory = string.IsNullOrWhiteSpace(medicalHistory) ? null : medicalHistory;
        patient.Allergies = string.IsNullOrWhiteSpace(allergies) ? null : allergies;
        patient.LastModificationTime = DateTime.Now;
        patient.LastModifierUserId = userId;

        if (patient.User != null)
        {
            patient.User.FullName = name;
            patient.User.PhoneNumber = (rawPhone.StartsWith('+') ? "+" : string.Empty) + phone;
        }
        else
        {
            patient.Name = name;
            patient.PhoneNumber = (rawPhone.StartsWith('+') ? "+" : string.Empty) + phone;
        }

        try
        {
            UnitOfWork.PatientRepository.Update(patient);
            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Updating the profile of patient {PatientId} failed", patient.PatientId);

            return response.GetErrorResponse("The profile could not be saved. Please try again.");
        }

        return await GetMyProfile();
    }

    private static PatientProfileDto BuildProfileDto(Patient patient, int appointmentCount, int recordCount)
    {
        return new PatientProfileDto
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
            AppointmentCount = appointmentCount,
            RecordCount = recordCount
        };
    }
}
