namespace MediCare.Application.BackEnd.Dto.DoctorDirectoryDto;

public class ClinicDetailsDto
{
    public int ClinicId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string AreaName { get; set; } = string.Empty;

    public string CityName { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public List<DoctorSearchResultDto> Doctors { get; set; } = new();
}
