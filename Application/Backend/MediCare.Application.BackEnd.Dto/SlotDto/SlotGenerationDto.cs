namespace MediCare.Application.BackEnd.Dto.SlotDto;

/// <summary>
/// Asks the generator to build the slots of a date range from the working
/// hours already saved for a clinic doctor.
/// </summary>
public class GenerateSlotsRequestDto
{
    /// <summary>One clinic doctor, or null for every doctor in scope.</summary>
    public int? ClinicDoctorId { get; set; }

    /// <summary>First day to generate. Defaults to today.</summary>
    public DateTime? DateFrom { get; set; }

    /// <summary>How many days to generate, starting at <see cref="DateFrom"/>.</summary>
    public int Days { get; set; } = 14;
}

public class SlotGenerationDoctorDto
{
    public int ClinicDoctorId { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public string ClinicName { get; set; } = string.Empty;

    public int ConsultationDurationMinutes { get; set; }

    public int Created { get; set; }

    public int Restored { get; set; }

    public int Removed { get; set; }

    public int Kept { get; set; }

    public int AvailableAfter { get; set; }

    /// <summary>Set when this doctor was skipped, for example no working hours.</summary>
    public string? Warning { get; set; }
}

public class SlotGenerationResultDto
{
    public DateTime From { get; set; }

    public DateTime To { get; set; }

    /// <summary>False for a preview, true when the changes were saved.</summary>
    public bool Applied { get; set; }

    public List<SlotGenerationDoctorDto> Doctors { get; set; } = new();

    public int Created => Doctors.Sum(item => item.Created);

    public int Restored => Doctors.Sum(item => item.Restored);

    public int Removed => Doctors.Sum(item => item.Removed);

    public int Kept => Doctors.Sum(item => item.Kept);

    public int AvailableAfter => Doctors.Sum(item => item.AvailableAfter);

    public string Summary
    {
        get
        {
            var verb = Applied ? "Generated" : "Would generate";

            return $"{verb} {Created} new slot(s), restored {Restored}, removed {Removed}, " +
                   $"kept {Kept}. {AvailableAfter} slot(s) available between " +
                   $"{From:ddd d MMM} and {To.AddDays(-1):ddd d MMM}.";
        }
    }
}

public class ClinicDoctorSlotOverviewDto
{
    public int ClinicDoctorId { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public string SpecializationName { get; set; } = string.Empty;

    public string ClinicName { get; set; } = string.Empty;

    public int ConsultationDurationMinutes { get; set; }

    public string WorkingDays { get; set; } = string.Empty;

    public int AvailableSlots { get; set; }

    public DateTime? NextAvailableAt { get; set; }
}
