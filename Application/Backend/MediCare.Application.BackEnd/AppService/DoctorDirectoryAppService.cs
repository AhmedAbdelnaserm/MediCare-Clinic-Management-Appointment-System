using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.DoctorDirectoryDto;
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
/// Read only directory used by the patient area: find a doctor by name,
/// specialization or clinic, and browse clinics.
/// </summary>
public class DoctorDirectoryAppService : BaseAppService, IDoctorDirectoryAppService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    public DoctorDirectoryAppService(
        IMapper mapper,
        ILocalizationService localization,
        ILogger<DoctorDirectoryAppService> logger,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
        : base(mapper, localization, logger, unitOfWork, currentUser)
    {
    }

    public async Task<ResponseDto<List<DoctorSearchResultDto>>> SearchDoctors(
        string? term = null,
        int? specializationId = null,
        int? clinicId = null)
    {
        var response = new ResponseDto<List<DoctorSearchResultDto>>();

        var doctors = await UnitOfWork.DoctorRepository.GetDoctors("User,Specialization,ClinicDoctors.Clinic");

        var normalizedTerm = Normalize(term);

        var results = doctors
            .Where(doctor => Matches(doctor, normalizedTerm, specializationId, clinicId))
            .Select(MapToDto)
            .OrderBy(doctor => doctor.DoctorName)
            .ToList();

        return response.GetSuccessResponse(results, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<ClinicSearchResultDto>>> SearchClinics(string? term = null)
    {
        var response = new ResponseDto<List<ClinicSearchResultDto>>();

        var clinics = await UnitOfWork.ClinicRepository.GetClinics("Area,ClinicDoctors");

        var normalizedTerm = Normalize(term);

        var results = clinics
            .Where(clinic => normalizedTerm == null || MatchesClinic(clinic, normalizedTerm))
            .Select(clinic => new ClinicSearchResultDto
            {
                ClinicId = clinic.ClinicId,
                Name = ClinicName(clinic),
                Address = clinic.Address,
                AreaName = clinic.Area == null ? string.Empty : AreaName(clinic.Area),
                PhoneNumber = clinic.PhoneNumber,
                DoctorsCount = clinic.ClinicDoctors.Count(clinicDoctor => clinicDoctor.IsActive && clinicDoctor.DeleteStatusId == NotDeleted)
            })
            .OrderBy(clinic => clinic.Name)
            .ToList();

        return response.GetSuccessResponse(results, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<TextValueBindingResponseDto>>> GetSpecializations()
    {
        var response = new ResponseDto<List<TextValueBindingResponseDto>>();

        var specializations = await UnitOfWork.SpecializationRepository.GetSpecializations();

        var result = specializations
            .Select(specialization => new TextValueBindingResponseDto
            {
                Id = specialization.SpecializationId,
                Name = string.IsNullOrWhiteSpace(specialization.EnName) ? specialization.ArName : specialization.EnName
            })
            .Where(item => !string.IsNullOrWhiteSpace(item.Name))
            .OrderBy(item => item.Name)
            .ToList();

        return response.GetSuccessResponse(result, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<TextValueBindingResponseDto>>> GetClinics()
    {
        var response = new ResponseDto<List<TextValueBindingResponseDto>>();

        var clinics = await UnitOfWork.ClinicRepository.GetClinics();

        var result = clinics
            .Select(clinic => new TextValueBindingResponseDto
            {
                Id = clinic.ClinicId,
                Name = ClinicName(clinic)
            })
            .OrderBy(item => item.Name)
            .ToList();

        return response.GetSuccessResponse(result, Localization.GeneralSuccess);
    }

    private static bool Matches(Doctor doctor, string? term, int? specializationId, int? clinicId)
    {
        if (specializationId.HasValue && doctor.SpecializationId != specializationId.Value)
            return false;

        var clinicDoctors = doctor.ClinicDoctors
            .Where(clinicDoctor => clinicDoctor.DeleteStatusId == NotDeleted)
            .ToList();

        if (clinicId.HasValue && clinicDoctors.All(clinicDoctor => clinicDoctor.ClinicId != clinicId.Value))
            return false;

        if (term == null)
            return true;

        if ((doctor.User?.FullName ?? string.Empty).ToLowerInvariant().Contains(term))
            return true;

        if ((doctor.DoctorDegree ?? string.Empty).ToLowerInvariant().Contains(term))
            return true;

        var specialization = doctor.Specialization;

        if (specialization != null)
        {
            if ((specialization.EnName ?? string.Empty).ToLowerInvariant().Contains(term))
                return true;

            if ((specialization.ArName ?? string.Empty).ToLowerInvariant().Contains(term))
                return true;
        }

        return clinicDoctors.Any(clinicDoctor =>
            ClinicName(clinicDoctor.Clinic).ToLowerInvariant().Contains(term));
    }

    private static bool MatchesClinic(Clinic clinic, string term)
    {
        if ((clinic.EnName ?? string.Empty).ToLowerInvariant().Contains(term))
            return true;

        if ((clinic.ArName ?? string.Empty).ToLowerInvariant().Contains(term))
            return true;

        if ((clinic.Address ?? string.Empty).ToLowerInvariant().Contains(term))
            return true;

        return clinic.Area != null && AreaName(clinic.Area).ToLowerInvariant().Contains(term);
    }

    private static DoctorSearchResultDto MapToDto(Doctor doctor)
    {
        var clinicDoctors = doctor.ClinicDoctors
            .Where(clinicDoctor => clinicDoctor.DeleteStatusId == NotDeleted)
            .ToList();

        return new DoctorSearchResultDto
        {
            DoctorId = doctor.DoctorId,
            DoctorName = string.IsNullOrWhiteSpace(doctor.User?.FullName) ? "MediCare Doctor" : doctor.User!.FullName!.Trim(),
            SpecializationId = doctor.SpecializationId,
            SpecializationName = SpecializationName(doctor.Specialization),
            ConsultationFee = doctor.ConsultationFee,
            DoctorDegree = doctor.DoctorDegree,
            ProfileImage = doctor.ProfileImage,
            ClinicIds = clinicDoctors.Select(clinicDoctor => clinicDoctor.ClinicId).Distinct().ToList(),
            Clinics = clinicDoctors
                .Select(clinicDoctor => ClinicName(clinicDoctor.Clinic))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct()
                .ToList()
        };
    }

    private static string? Normalize(string? term)
    {
        if (string.IsNullOrWhiteSpace(term))
            return null;

        return term.Trim().ToLowerInvariant();
    }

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

    private static string AreaName(Area? area)
    {
        if (area == null)
            return string.Empty;

        return string.IsNullOrWhiteSpace(area.EnName) ? area.ArName : area.EnName;
    }
}
