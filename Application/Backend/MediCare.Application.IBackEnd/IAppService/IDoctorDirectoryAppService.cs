using MediCare.Application.BackEnd.Dto.DoctorDirectoryDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface IDoctorDirectoryAppService
{
    /// <summary>Search doctors by name, specialty or clinic name.</summary>
    Task<ResponseDto<List<DoctorSearchResultDto>>> SearchDoctors(string? term = null, int? specializationId = null, int? clinicId = null);

    /// <summary>Search clinics by name, address or area.</summary>
    Task<ResponseDto<List<ClinicSearchResultDto>>> SearchClinics(string? term = null);

    /// <summary>One doctor with their clinics, for the details page.</summary>
    Task<ResponseDto<DoctorSearchResultDto>> GetDoctor(int doctorId);

    /// <summary>One clinic with its active doctors, for the details page.</summary>
    Task<ResponseDto<ClinicDetailsDto>> GetClinic(int clinicId);

    Task<ResponseDto<List<TextValueBindingResponseDto>>> GetSpecializations();

    Task<ResponseDto<List<TextValueBindingResponseDto>>> GetClinics();

    /// <summary>Every city, for the City filter.</summary>
    Task<ResponseDto<List<TextValueBindingResponseDto>>> GetCityOptions();

    /// <summary>Every area with its city, for the dependent Area filter.</summary>
    Task<ResponseDto<List<AreaOptionDto>>> GetAreaOptions();
}
