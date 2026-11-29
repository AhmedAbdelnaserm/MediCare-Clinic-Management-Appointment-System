using MediCare.Core.Entity.Base;
using System.ComponentModel.DataAnnotations;

namespace MediCare.Core.Entity.Entity;

/// <summary>A doctor's time off (vacation, sick leave, a day off). While a leave
/// covers a date, slot generation skips it and bookings into it are rejected.
/// Dates are inclusive: a leave from Monday to Wednesday covers all three days.</summary>
public class DoctorTimeOff : BaseEntity
{
    public int DoctorTimeOffId { get; set; }

    public int DoctorId { get; set; }
    public Doctor Doctor { get; set; } = null!;

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    [MaxLength(300)]
    public string? Reason { get; set; }
}
