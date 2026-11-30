using MediCare.Application.BackEnd.Dto.DoctorDirectoryDto;
using MediCare.Common.Dto;
using MediCare.Presentation.Web.Frontend.Mvc.Helpers;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Patient;

public class DoctorSearchViewModel
{
    public string? Term { get; set; }

    public int? SpecializationId { get; set; }

    public int? ClinicId { get; set; }

    public int? CityId { get; set; }

    public int? AreaId { get; set; }

    public List<TextValueBindingResponseDto> Specializations { get; set; } = new();

    public List<TextValueBindingResponseDto> Clinics { get; set; } = new();

    public List<TextValueBindingResponseDto> Cities { get; set; } = new();

    public List<AreaOptionDto> Areas { get; set; } = new();

    public PagerModel DoctorPager { get; set; } = new();

    public PagerModel ClinicPager { get; set; } = new();

    public List<DoctorSearchResultDto> Doctors { get; set; } = new();

    public List<ClinicSearchResultDto> ClinicResults { get; set; } = new();

    public string? Error { get; set; }

    public bool HasFilters => !string.IsNullOrWhiteSpace(Term) || SpecializationId.HasValue || ClinicId.HasValue || CityId.HasValue || AreaId.HasValue;
}
