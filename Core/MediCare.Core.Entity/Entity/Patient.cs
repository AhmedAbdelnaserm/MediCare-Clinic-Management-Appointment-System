using MediCare.Core.Entity.Base;
using System.ComponentModel.DataAnnotations;

namespace MediCare.Core.Entity.Entity;

public class Patient : BaseEntity
{
    public int PatientId { get; set; }

    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    // Walk-in patients registered at a clinic desk have no account, so their
    // name and phone live here instead of on ApplicationUser. Both stay null
    // for registered patients, whose details come from User.
    [MaxLength(200)]
    public string? Name { get; set; }

    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    public DateOnly? DateOfBirth { get; set; }
    public string? GenderId { get; set; }
    public string? MedicalHistory { get; set; }
    public string? Allergies { get; set; }

    public ICollection<Appointment> Appointments { get; set; }
        = new List<Appointment>();

    public ICollection<MedicalRecord> MedicalRecords { get; set; }
        = new List<MedicalRecord>();
}
