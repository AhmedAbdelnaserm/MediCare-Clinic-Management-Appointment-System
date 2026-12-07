namespace MediCare.Application.BackEnd.Dto.AppointmentDto;

public class DoctorScheduleItemDto
{
    public int ClinicId { get; set; }

    public string ClinicName { get; set; } = string.Empty;

    public DayOfWeek DayOfWeek { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public int ConsultationDurationMinutes { get; set; }

    public decimal ConsultationFee { get; set; }

    public bool IsActive { get; set; }
}
