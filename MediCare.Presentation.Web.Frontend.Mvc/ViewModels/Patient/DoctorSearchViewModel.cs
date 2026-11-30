using MediCare.Application.BackEnd.Dto.DoctorDirectoryDto;
using MediCare.Common.Dto;

namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Patient;

public class DoctorSearchViewModel
{
    public string? Term { get; set; }

    public int? SpecializationId { get; set; }

    public int? ClinicId { get; set; }

    public int? AreaId { get; set; }

    public List<TextValueBindingResponseDto> Specializations { get; set; } = new();

    public List<TextValueBindingResponseDto> Clinics { get; set; } = new();

    public List<TextValueBindingResponseDto> Areas { get; set; } = new();

    public List<DoctorSearchResultDto> Doctors { get; set; } = new();

    public List<ClinicSearchResultDto> ClinicResults { get; set; } = new();

    public string? Error { get; set; }

    public bool HasFilters => !string.IsNullOrWhiteSpace(Term) || SpecializationId.HasValue || ClinicId.HasValue || AreaId.HasValue;
}
