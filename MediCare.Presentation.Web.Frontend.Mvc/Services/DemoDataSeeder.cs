using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Infrastructure.Repository.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Presentation.Web.Frontend.Mvc.Services;

/// <summary>Fills an empty database with a small, presentable dataset for demos:
/// one clinic with an admin, two doctors with working hours and open slots for
/// the coming days, a patient with a past visit (with a medical record) and two
/// upcoming appointments, and one walk-in patient for the desk flow. Runs only
/// in Development when "DemoSeed:Enabled" is true, and only while no clinic
/// exists, so it never touches a real database. Demo password: Demo@123.</summary>
public static class DemoDataSeeder
{
    public const string DemoPassword = "Demo@123";

    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    public static async Task SeedAsync(IServiceProvider services, ILogger logger)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        if (await context.Clinics.AnyAsync())
        {
            logger.LogInformation("Demo seed skipped: a clinic already exists.");
            return;
        }

        var area = await context.Areas.OrderBy(item => item.AreaId).FirstOrDefaultAsync();

        if (area == null)
        {
            logger.LogWarning("Demo seed skipped: no areas are seeded yet.");
            return;
        }

        var specializations = await context.Specializations
            .OrderBy(item => item.SpecializationId)
            .Take(2)
            .ToListAsync();

        if (specializations.Count == 0)
        {
            logger.LogWarning("Demo seed skipped: no specializations are seeded yet.");
            return;
        }

        var now = DateTime.Now;
        var stamp = DateTime.UtcNow;

        // ---- Accounts ----
        var admin = await CreateUser(userManager, "admin@medicare.test", "Clinic Admin", null, UserRolesEnum.ClinicAdmin);
        var doctorOneUser = await CreateUser(userManager, "doctor1@medicare.test", "Ahmed Ali", null, UserRolesEnum.Doctor);
        var doctorTwoUser = await CreateUser(userManager, "doctor2@medicare.test", "Mona Samy", null, UserRolesEnum.Doctor);
        var patientUser = await CreateUser(userManager, "patient@medicare.test", "Sara Mohamed", "01055512345", UserRolesEnum.Patient);

        if (admin == null || doctorOneUser == null || doctorTwoUser == null || patientUser == null)
        {
            logger.LogWarning("Demo seed skipped: demo accounts could not be created (they may already exist).");
            return;
        }

        // ---- Clinic ----
        var clinic = new Clinic
        {
            EnName = "City Care Clinic",
            ArName = "City Care Clinic",
            EnDescription = "General and dental care",
            ArDescription = "General and dental care",
            Address = "12 Nile Street",
            PhoneNumber = "0223456789",
            AreaId = area.AreaId,
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        };

        context.Clinics.Add(clinic);
        await context.SaveChangesAsync();

        context.ClinicStaffs.Add(new ClinicStaff
        {
            UserId = admin.Id,
            ClinicId = clinic.ClinicId,
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        });

        // ---- Doctors ----
        var doctorOne = await AddDoctor(context, doctorOneUser, specializations[0].SpecializationId, 350m, stamp);
        var doctorTwo = await AddDoctor(context, doctorTwoUser,
            specializations.Count > 1 ? specializations[1].SpecializationId : specializations[0].SpecializationId,
            250m, stamp);

        var clinicDoctorOne = AddClinicDoctor(context, clinic.ClinicId, doctorOne.DoctorId, 30, stamp);
        var clinicDoctorTwo = AddClinicDoctor(context, clinic.ClinicId, doctorTwo.DoctorId, 30, stamp);

        await context.SaveChangesAsync();

        // Working hours: Sunday to Thursday, 9:00 - 17:00.
        foreach (var clinicDoctor in new[] { clinicDoctorOne, clinicDoctorTwo })
        {
            for (var day = DayOfWeek.Sunday; day <= DayOfWeek.Thursday; day++)
            {
                context.WorkingHours.Add(new WorkingHour
                {
                    ClinicDoctorId = clinicDoctor.ClinicDoctorId,
                    DayOfWeek = day,
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(17, 0),
                    CreationTime = stamp,
                    LastModificationTime = stamp,
                    DeleteStatusId = NotDeleted
                });
            }
        }

        await context.SaveChangesAsync();

        // ---- Slots for the next 7 days ----
        foreach (var clinicDoctor in new[] { clinicDoctorOne, clinicDoctorTwo })
        {
            for (var offset = 0; offset < 7; offset++)
            {
                var date = now.Date.AddDays(offset);

                var hours = await context.WorkingHours
                    .Where(item => item.ClinicDoctorId == clinicDoctor.ClinicDoctorId
                                   && item.DayOfWeek == date.DayOfWeek
                                   && item.DeleteStatusId == NotDeleted)
                    .ToListAsync();

                foreach (var hour in hours)
                {
                    var start = date.Add(hour.StartTime.ToTimeSpan());
                    var end = date.Add(hour.EndTime.ToTimeSpan());

                    while (start.AddMinutes(30) <= end)
                    {
                        if (start > now)
                        {
                            context.Slots.Add(new Slot
                            {
                                ClinicDoctorId = clinicDoctor.ClinicDoctorId,
                                SlotDateTime = start,
                                IsAvailable = true,
                                CreationTime = stamp,
                                LastModificationTime = stamp,
                                DeleteStatusId = NotDeleted
                            });
                        }

                        start = start.AddMinutes(30);
                    }
                }
            }
        }

        await context.SaveChangesAsync();

        // ---- Patient ----
        var patient = new Patient
        {
            UserId = patientUser.Id,
            GenderId = ((int)GenderEnum.Female).ToString(),
            DateOfBirth = new DateOnly(1998, 4, 12),
            MedicalHistory = "No chronic conditions.",
            Allergies = "Penicillin",
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        };

        context.Patients.Add(patient);

        // One walk-in for the desk flow demo.
        context.Patients.Add(new Patient
        {
            Name = "Walk-in Demo",
            PhoneNumber = "01511122233",
            GenderId = ((int)GenderEnum.Male).ToString(),
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        });

        await context.SaveChangesAsync();

        // ---- Appointments: one past with a record, two upcoming ----
        var yesterday = now.Date.AddDays(-1).AddHours(11);

        var pastSlot = new Slot
        {
            ClinicDoctorId = clinicDoctorOne.ClinicDoctorId,
            SlotDateTime = yesterday,
            IsAvailable = false,
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        };

        context.Slots.Add(pastSlot);
        await context.SaveChangesAsync();

        var pastAppointment = new Appointment
        {
            PatientId = patient.PatientId,
            SlotId = pastSlot.SlotId,
            StartAt = yesterday,
            EndAt = yesterday.AddMinutes(30),
            AppointmentStatusId = (int)AppointmentStatus.Completed,
            BookedByUserId = patientUser.Id,
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        };

        context.Appointments.Add(pastAppointment);
        await context.SaveChangesAsync();

        var record = new MedicalRecord
        {
            AppointmentId = pastAppointment.AppointmentId,
            PatientId = patient.PatientId,
            DoctorId = doctorOne.DoctorId,
            IsCurrent = true,
            Symptoms = "Fever, cough",
            Diagnosis = "Seasonal flu",
            TreatmentNotes = "Rest and fluids",
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        };

        context.MedicalRecords.Add(record);
        await context.SaveChangesAsync();

        var prescription = new Prescription
        {
            MedicalRecordId = record.MedicalRecordId,
            GeneralInstructions = "Drink plenty of fluids",
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        };

        context.Prescriptions.Add(prescription);
        await context.SaveChangesAsync();

        context.PrescriptionItems.Add(new PrescriptionItem
        {
            PrescriptionId = prescription.PrescriptionId,
            MedicationName = "Paracetamol",
            Dosage = "500 mg",
            Frequency = "Twice a day",
            Duration = "3 days",
            Instructions = "After food",
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        });

        // Two upcoming appointments on the next working day with open slots.
        var upcomingSlots = await context.Slots
            .Where(slot => slot.ClinicDoctorId == clinicDoctorOne.ClinicDoctorId
                           && slot.IsAvailable
                           && slot.SlotDateTime > now
                           && slot.DeleteStatusId == NotDeleted)
            .OrderBy(slot => slot.SlotDateTime)
            .Take(2)
            .ToListAsync();

        foreach (var slot in upcomingSlots)
        {
            slot.IsAvailable = false;

            context.Appointments.Add(new Appointment
            {
                PatientId = patient.PatientId,
                SlotId = slot.SlotId,
                StartAt = slot.SlotDateTime,
                EndAt = slot.SlotDateTime.AddMinutes(30),
                AppointmentStatusId = (int)AppointmentStatus.Confirmed,
                BookedByUserId = patientUser.Id,
                CreationTime = stamp,
                LastModificationTime = stamp,
                DeleteStatusId = NotDeleted
            });
        }

        await context.SaveChangesAsync();

        logger.LogInformation("Demo seed done: clinic, 2 doctors, patient, walk-in, slots and appointments created.");
    }

    private static async Task<ApplicationUser?> CreateUser(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        string? phone,
        UserRolesEnum role)
    {
        var existing = await userManager.FindByEmailAsync(email);

        if (existing != null)
            return null;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            PhoneNumber = phone
        };

        var created = await userManager.CreateAsync(user, DemoPassword);

        if (!created.Succeeded)
            return null;

        await userManager.AddToRoleAsync(user, role.ToString());

        return user;
    }

    private static async Task<Doctor> AddDoctor(
        ApplicationDbContext context,
        ApplicationUser user,
        int specializationId,
        decimal fee,
        DateTime stamp)
    {
        var doctor = new Doctor
        {
            UserId = user.Id,
            SpecializationId = specializationId,
            ConsultationFee = fee,
            DoctorDegree = "MD",
            EnName = user.FullName ?? "Doctor",
            ArName = user.FullName ?? "Doctor",
            EnDescription = "General practitioner with 10 years of experience in family medicine.",
            ArDescription = "General practitioner with 10 years of experience in family medicine.",
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        };

        context.Doctors.Add(doctor);
        await context.SaveChangesAsync();

        return doctor;
    }

    private static ClinicDoctor AddClinicDoctor(
        ApplicationDbContext context,
        int clinicId,
        int doctorId,
        int durationMinutes,
        DateTime stamp)
    {
        var row = new ClinicDoctor
        {
            ClinicId = clinicId,
            DoctorId = doctorId,
            ConsultationDurationMinutes = durationMinutes,
            IsActive = true,
            CreationTime = stamp,
            LastModificationTime = stamp,
            DeleteStatusId = NotDeleted
        };

        context.ClinicDoctors.Add(row);

        return row;
    }
}
