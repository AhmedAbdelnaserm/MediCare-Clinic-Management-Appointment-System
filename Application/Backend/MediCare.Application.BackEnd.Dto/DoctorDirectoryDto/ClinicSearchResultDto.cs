namespace MediCare.Application.BackEnd.Dto.DoctorDirectoryDto;

public class ClinicSearchResultDto
{
    public int ClinicId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int AreaId { get; set; }

    public int CityId { get; set; }

    public string Address { get; set; } = string.Empty;

    public string AreaName { get; set; } = string.Empty;

    public string CityName { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public int DoctorsCount { get; set; }
}
