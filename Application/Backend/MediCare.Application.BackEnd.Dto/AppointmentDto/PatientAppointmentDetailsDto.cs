namespace MediCare.Application.BackEnd.Dto.AppointmentDto;

/// <summary>Full details of one of the signed-in patient's own appointments.</summary>
public class PatientAppointmentDetailsDto : AppointmentDto
{
    public string? CancellationReason { get; set; }

    /// <summary>True while the appointment is confirmed and still in the future.</summary>
    public bool CanReschedule { get; set; }
}
