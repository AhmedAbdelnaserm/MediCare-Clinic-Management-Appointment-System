namespace MediCare.Application.BackEnd.Dto.SuperAdminDto;

public class SuperAdminDoctorDto
{
    public int DoctorId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string SpecializationName { get; set; } = string.Empty;

    public string DoctorDegree { get; set; } = string.Empty;

    public List<string> ClinicNames { get; set; } = new();

    public DateTime JoinedAt { get; set; }

    public int AppointmentCount { get; set; }

    public int RecordCount { get; set; }
}

public class SuperAdminPatientDto
{
    public int PatientId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string Gender { get; set; } = string.Empty;

    public DateTime JoinedAt { get; set; }

    public int AppointmentCount { get; set; }

    public int RecordCount { get; set; }
}

public class SuperAdminAppointmentDto
{
    public int AppointmentId { get; set; }

    public string PatientName { get; set; } = string.Empty;

    public string DoctorName { get; set; } = string.Empty;

    public string ClinicName { get; set; } = string.Empty;

    public string SpecializationName { get; set; } = string.Empty;

    public DateTime StartAt { get; set; }

    public DateTime EndAt { get; set; }

    public int AppointmentStatusId { get; set; }

    public string StatusName { get; set; } = string.Empty;

    public DateTime? CancelledAtUtc { get; set; }

    public string? CancellationReason { get; set; }

    public bool HasMedicalRecord { get; set; }

    public DateTime BookedAt { get; set; }
}
