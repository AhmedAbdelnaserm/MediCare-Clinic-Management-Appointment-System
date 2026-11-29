using MediCare.Core.Entity.Base;

namespace MediCare.Core.Entity.Entity;

public class Appointment : BaseEntity
{
    public int AppointmentId { get; set; }

    public int PatientId { get; set; }
    public Patient Patient { get; set; } = null!;

    public int SlotId { get; set; }
    public Slot Slot { get; set; } = null!;

    public string? BookedByUserId { get; set; } //=> BY admin or patient
    public ApplicationUser? BookedByUser { get; set; }

    // Snapshot of the booked appointment time.
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }

    public int AppointmentStatusId { get; set; } = 1;

    public DateTime? CancelledAtUtc { get; set; }

    /// <summary>Set when the reminder email for this appointment went out,
    /// so the reminder service never sends it twice.</summary>
    public DateTime? ReminderSentAtUtc { get; set; }
    public string? CancellationReason { get; set; }

    /// <summary>Every version of the visit's record. The current one has IsCurrent = true;
    /// older versions stay for history, so a visit can have more than one row.</summary>
    public ICollection<MedicalRecord> MedicalRecords { get; set; }
        = new List<MedicalRecord>();
}
