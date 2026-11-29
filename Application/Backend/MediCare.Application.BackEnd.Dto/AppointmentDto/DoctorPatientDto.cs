namespace MediCare.Application.BackEnd.Dto.AppointmentDto;

public class DoctorPatientDto
{
    public int PatientId { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public string Gender { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    public DateTime? LastVisitAt { get; set; }

    public DateTime? NextVisitAt { get; set; }

    public int AppointmentsCount { get; set; }

    public int RecordsCount { get; set; }
}
