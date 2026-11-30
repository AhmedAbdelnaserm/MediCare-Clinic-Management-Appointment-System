namespace MediCare.Application.BackEnd.Dto.DoctorDirectoryDto;

public class DoctorSearchResultDto
{
    public int DoctorId { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public int SpecializationId { get; set; }

    public string SpecializationName { get; set; } = string.Empty;

    public decimal ConsultationFee { get; set; }

    public string? DoctorDegree { get; set; }

    public string? ProfileImage { get; set; }

    public string? Bio { get; set; }

    public List<int> ClinicIds { get; set; } = new();

    public List<string> Clinics { get; set; } = new();
}
