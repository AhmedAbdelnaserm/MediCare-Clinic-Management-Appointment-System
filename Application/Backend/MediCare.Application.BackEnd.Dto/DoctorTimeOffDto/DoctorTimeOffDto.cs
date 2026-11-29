namespace MediCare.Application.BackEnd.Dto.DoctorTimeOffDto;

public class DoctorTimeOffDto
{
    public int DoctorTimeOffId { get; set; }

    public int DoctorId { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public string SpecializationName { get; set; } = string.Empty;

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public string? Reason { get; set; }
}

public class CreateDoctorTimeOffRequestDto
{
    public int DoctorId { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public string? Reason { get; set; }
}

public class CancelledBookingDto
{
    public int AppointmentId { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public DateTime StartAt { get; set; }
}

public class DoctorTimeOffResultDto
{
    public DoctorTimeOffDto TimeOff { get; set; } = new();

    public List<CancelledBookingDto> CancelledAppointments { get; set; } = new();

    public int RemovedSlots { get; set; }
}
