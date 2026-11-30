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

        var doctors = await UnitOfWork.DoctorRepository.GetDoctors("User,Specialization,ClinicDoctors.Clinic.Area");
        var cityNames = await GetCityNames();

        var normalizedTerm = Normalize(term);

        // Doctors with no active clinic assignment stay hidden from patients.
        var results = doctors
            .Where(doctor => doctor.ClinicDoctors.Any(
                clinicDoctor => clinicDoctor.IsActive && clinicDoctor.DeleteStatusId == NotDeleted))
            .Where(doctor => Matches(doctor, normalizedTerm, specializationId, clinicId, cityNames))
            .Select(MapToDto)
            .OrderBy(doctor => doctor.DoctorName)
            .ToList();

        return response.GetSuccessResponse(results, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<ClinicSearchResultDto>>> SearchClinics(string? term = null)
    {
        var response = new ResponseDto<List<ClinicSearchResultDto>>();

        var clinics = await UnitOfWork.ClinicRepository.GetClinics("Area,ClinicDoctors");
        var cityNames = await GetCityNames();

        var normalizedTerm = Normalize(term);

        var results = clinics
            .Where(clinic => normalizedTerm == null || MatchesClinic(clinic, normalizedTerm, cityNames))
            .Select(clinic => new ClinicSearchResultDto
            {
                ClinicId = clinic.ClinicId,
                Name = ClinicName(clinic),
                AreaId = clinic.AreaId,
                CityId = clinic.Area?.CityId ?? 0,
                Address = clinic.Address,
                AreaName = clinic.Area == null ? string.Empty : AreaName(clinic.Area),
                CityName = clinic.Area != null && cityNames.TryGetValue(clinic.Area.CityId, out var city) ? city : string.Empty,
                PhoneNumber = clinic.PhoneNumber,
                DoctorsCount = clinic.ClinicDoctors.Count(clinicDoctor => clinicDoctor.IsActive && clinicDoctor.DeleteStatusId == NotDeleted)
            })
            .OrderBy(clinic => clinic.Name)
            .ToList();

        return response.GetSuccessResponse(results, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<DoctorSearchResultDto>> GetDoctor(int doctorId)
    {
        var response = new ResponseDto<DoctorSearchResultDto>();

        var doctors = await UnitOfWork.DoctorRepository.GetWhereAsync(
            doctor => doctor.DoctorId == doctorId && doctor.DeleteStatusId == NotDeleted,
            "User,Specialization,ClinicDoctors.Clinic.Area");
        var doctor = doctors.FirstOrDefault();

        var hasActiveClinic = doctor?.ClinicDoctors.Any(
            clinicDoctor => clinicDoctor.IsActive && clinicDoctor.DeleteStatusId == NotDeleted) == true;

        if (doctor == null || !hasActiveClinic)
        {
            return response.GetErrorResponse("This doctor is not available.");
        }

        return response.GetSuccessResponse(MapToDto(doctor), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<ClinicDetailsDto>> GetClinic(int clinicId)
    {
        var response = new ResponseDto<ClinicDetailsDto>();

        var clinics = await UnitOfWork.ClinicRepository.GetWhereAsync(
            clinic => clinic.ClinicId == clinicId && clinic.DeleteStatusId == NotDeleted,
            "Area,ClinicDoctors.Doctor.User,ClinicDoctors.Doctor.Specialization");
        var clinic = clinics.FirstOrDefault();
        if (clinic == null)
        {
            return response.GetErrorResponse("Clinic not found.");
        }

        var cityNames = await GetCityNames();

        var doctors = clinic.ClinicDoctors
            .Where(clinicDoctor => clinicDoctor.IsActive && clinicDoctor.DeleteStatusId == NotDeleted)
            .Select(clinicDoctor => clinicDoctor.Doctor)
            .Where(doctor => doctor.DeleteStatusId == NotDeleted)
            .Select(MapToDto)
            .OrderBy(doctor => doctor.DoctorName)
            .ToList();

        return response.GetSuccessResponse(new ClinicDetailsDto
        {
            ClinicId = clinic.ClinicId,
            Name = ClinicName(clinic),
            Address = clinic.Address,
            AreaName = clinic.Area == null ? string.Empty : AreaName(clinic.Area),
            CityName = clinic.Area != null && cityNames.TryGetValue(clinic.Area.CityId, out var city) ? city : string.Empty,
            PhoneNumber = clinic.PhoneNumber,
            Doctors = doctors
        }, Localization.GeneralSuccess);
    }

    private async Task<IReadOnlyDictionary<int, string>> GetCityNames()
    {
        var cities = await UnitOfWork.CityRepository.GetCities();

        return cities.ToDictionary(
            city => city.CityId,
            city => string.IsNullOrWhiteSpace(city.EnName) ? city.ArName : city.EnName);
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

    public async Task<ResponseDto<List<TextValueBindingResponseDto>>> GetCityOptions()
    {
        var response = new ResponseDto<List<TextValueBindingResponseDto>>();

        var cities = await UnitOfWork.CityRepository.GetCities();

        var result = cities
            .Select(city => new TextValueBindingResponseDto
            {
                Id = city.CityId,
                Name = string.IsNullOrWhiteSpace(city.EnName) ? city.ArName : city.EnName
            })
            .Where(item => !string.IsNullOrWhiteSpace(item.Name))
            .OrderBy(item => item.Name)
            .ToList();

        return response.GetSuccessResponse(result, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<List<AreaOptionDto>>> GetAreaOptions()
    {
        var response = new ResponseDto<List<AreaOptionDto>>();

        var areas = await UnitOfWork.AreaRepository.GetAreas();

        var result = areas
            .Select(area => new AreaOptionDto
            {
                Id = area.AreaId,
                CityId = area.CityId,
                Name = AreaName(area)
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

    private static bool Matches(
        Doctor doctor,
        string? term,
        int? specializationId,
        int? clinicId,
        IReadOnlyDictionary<int, string> cityNames)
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
        {
            var clinic = clinicDoctor.Clinic;
            if (clinic == null)
                return false;

            if (ClinicName(clinic).ToLowerInvariant().Contains(term))
                return true;

            if (clinic.Area != null && AreaName(clinic.Area).ToLowerInvariant().Contains(term))
                return true;

            return clinic.Area != null
                && cityNames.TryGetValue(clinic.Area.CityId, out var cityName)
                && cityName.ToLowerInvariant().Contains(term);
        });
    }

    private static bool MatchesClinic(Clinic clinic, string term, IReadOnlyDictionary<int, string> cityNames)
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
            Bio = string.IsNullOrWhiteSpace(doctor.EnDescription) ? null : doctor.EnDescription.Trim(),
            ClinicIds = clinicDoctors.Select(clinicDoctor => clinicDoctor.ClinicId).Distinct().ToList(),
            // Clinics and ClinicIds stay index-aligned (one name per clinic id).
            Clinics = clinicDoctors
                .GroupBy(clinicDoctor => clinicDoctor.ClinicId)
                .Select(group => ClinicName(group.First().Clinic))
                .Where(name => !string.IsNullOrWhiteSpace(name))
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
