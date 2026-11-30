namespace MediCare.Application.BackEnd.Dto.DoctorDto;

/// <summary>The signed-in doctor's own public profile (bio and photo).</summary>
public class DoctorProfileDto
{
    public int DoctorId { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public string? Bio { get; set; }

    public bool HasPhoto { get; set; }
}
