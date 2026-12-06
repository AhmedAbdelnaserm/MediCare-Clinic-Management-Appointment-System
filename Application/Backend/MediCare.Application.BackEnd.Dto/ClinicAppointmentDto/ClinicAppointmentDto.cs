namespace MediCare.Application.BackEnd.Dto.ClinicAppointmentDto;

public class ClinicPatientDto
{
    public int PatientId { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public string? Gender { get; set; }

    /// <summary>Visits that actually happened: past and not cancelled.</summary>
    public int VisitsCount { get; set; }

    public DateTime? LastVisitAt { get; set; }

    public DateTime? NextVisitAt { get; set; }
}

public class ClinicSlotDto
{
    public int SlotId { get; set; }

    public int DoctorId { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public string SpecializationName { get; set; } = string.Empty;

    public int ClinicId { get; set; }

    public string ClinicName { get; set; } = string.Empty;

    public DateTime StartAt { get; set; }

    public int DurationMinutes { get; set; }
}

public class BookClinicAppointmentRequestDto
{
    public int PatientId { get; set; }

    public int SlotId { get; set; }
}

public class CreateWalkInPatientDto
{
    public string Name { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string? GenderId { get; set; }
}
