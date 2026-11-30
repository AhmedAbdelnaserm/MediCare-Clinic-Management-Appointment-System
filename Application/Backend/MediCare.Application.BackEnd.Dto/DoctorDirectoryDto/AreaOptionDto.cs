namespace MediCare.Application.BackEnd.Dto.DoctorDirectoryDto;

/// <summary>One area for a dependent City / Area filter.</summary>
public class AreaOptionDto
{
    public int Id { get; set; }

    public int CityId { get; set; }

    public string Name { get; set; } = string.Empty;
}
