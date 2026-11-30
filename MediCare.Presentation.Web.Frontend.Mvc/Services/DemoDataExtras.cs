using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Infrastructure.Repository.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Presentation.Web.Frontend.Mvc.Services;

/// <summary>More demo clinics for testing: each with its own clinic admin, two
/// doctors (different specializations), working hours and open slots for the
/// next 14 days. Safe to run again: every account, clinic, doctor link, working
/// hour and slot is created only when it does not exist yet. Same rules as the
/// first seeder: Development only, DemoSeed:Enabled, no migration, no schema
/// change. Demo password: Demo@123.</summary>
public static class DemoDataExtras
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;
    private const int SlotMinutes = 30;
    private const int SlotDays = 14;

    private sealed record DoctorSpec(string Email, string Name, string Specialization, decimal Fee, string Bio);

    private sealed record ClinicSpec(string Name, string Description, string Address, string Phone,
        string AdminEmail, string AdminName, DoctorSpec[] Doctors);

    private static readonly ClinicSpec[] Clinics =
    [
        new("Nile Heart Center", "Cardiology and internal medicine", "5 Corniche Road", "0221110001",
            "nile.admin@medicare.test", "Nile Clinic Admin",
            [
                new("nile.doc1@medicare.test", "Karim Hassan", "Cardiology", 500m, "Consultant cardiologist, 12 years of experience in heart disease and blood pressure."),
                new("nile.doc2@medicare.test", "Laila Fouad", "Internal Medicine", 300m, "Internal medicine specialist focused on diabetes and chronic conditions.")
            ]),
        new("Little Stars Pediatrics", "Children's health and vaccination", "20 Garden Street", "0221110002",
            "stars.admin@medicare.test", "Stars Clinic Admin",
            [
                new("stars.doc1@medicare.test", "Nour Adel", "Pediatrics", 280m, "Pediatrician for newborns, children and teens. Vaccinations and growth follow-up."),
                new("stars.doc2@medicare.test", "Omar Zaki", "Pediatrics", 250m, "Pediatrician with a special interest in child nutrition and allergies.")
            ]),
        new("Glow Skin Clinic", "Skin, hair and cosmetic dermatology", "8 Market Square", "0221110003",
            "glow.admin@medicare.test", "Glow Clinic Admin",
            [
                new("glow.doc1@medicare.test", "Hana Mostafa", "Dermatology", 400m, "Dermatologist treating acne, eczema and hair loss."),
                new("glow.doc2@medicare.test", "Tarek Salem", "Dermatology", 350m, "Dermatologist and laser specialist.")
            ]),
        new("Bone and Joint Center", "Orthopedics and sports injuries", "31 University Avenue", "0221110004",
            "bone.admin@medicare.test", "Bone Clinic Admin",
            [
                new("bone.doc1@medicare.test", "Yara Nabil", "Orthopedics", 450m, "Orthopedic surgeon for joints and sports injuries."),
                new("bone.doc2@medicare.test", "Hossam Ragab", "Neurology", 420m, "Neurologist for headaches, nerve pain and back problems.")
            ])
    ];

    public static async Task SeedAsync(IServiceProvider services, ILogger logger)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        var areas = await context.Areas.OrderBy(item => item.AreaId).Take(Clinics.Length).ToListAsync();
        var specializations = await context.Specializations.OrderBy(item => item.SpecializationId).ToListAsync();

        if (areas.Count == 0 || specializations.Count == 0)
        {
            logger.LogWarning("Extra demo seed skipped: areas or specializations are not seeded yet.");
            return;
        }

        var stamp = DateTime.UtcNow;
        var now = DateTime.Now;
        var created = 0;

        // Older demo doctors still carry the placeholder bio. Replace it only when it is unchanged.
        var olderBios = new Dictionary<string, string>
        {
            ["doctor1@medicare.test"] = "Family and internal medicine doctor with 10 years of experience in chronic care and check-ups.",
            ["doctor2@medicare.test"] = "Cardiologist focused on blood pressure, heart rhythm and preventive care."
        };

        foreach (var (email, bio) in olderBios)
        {
            var user = await userManager.FindByEmailAsync(email);
            var doctor = user == null ? null : await context.Doctors.FirstOrDefaultAsync(item => item.UserId == user.Id);

            if (doctor != null && string.Equals(doctor.EnDescription, "Demo doctor", StringComparison.Ordinal))
            {
                doctor.EnDescription = bio;
                doctor.ArDescription = bio;
                await context.SaveChangesAsync();
            }
        }

        for (var index = 0; index < Clinics.Length; index++)
        {
            var spec = Clinics[index];
            var area = areas[index % areas.Count];

            var clinic = await context.Clinics.FirstOrDefaultAsync(item => item.EnName == spec.Name && item.DeleteStatusId == NotDeleted);

            if (clinic == null)
            {
                clinic = new Clinic
                {
                    EnName = spec.Name,
                    ArName = spec.Name,
                    EnDescription = spec.Description,
                    ArDescription = spec.Description,
                    Address = spec.Address,
                    PhoneNumber = spec.Phone,
                    AreaId = area.AreaId,
                    CreationTime = stamp,
                    LastModificationTime = stamp,
                    DeleteStatusId = NotDeleted
                };
                context.Clinics.Add(clinic);
                await context.SaveChangesAsync();
                created++;
            }

            var admin = await GetOrCreateUser(userManager, spec.AdminEmail, spec.AdminName, UserRolesEnum.ClinicAdmin);

            if (admin != null && !await context.ClinicStaffs.AnyAsync(item => item.UserId == admin.Id))
            {
                context.ClinicStaffs.Add(new ClinicStaff
                {
                    UserId = admin.Id,
                    ClinicId = clinic.ClinicId,
                    CreationTime = stamp,
                    LastModificationTime = stamp,
                    DeleteStatusId = NotDeleted
                });
                await context.SaveChangesAsync();
            }

            foreach (var doctorSpec in spec.Doctors)
            {
                var user = await GetOrCreateUser(userManager, doctorSpec.Email, doctorSpec.Name, UserRolesEnum.Doctor);
                if (user == null)
                    continue;

                var doctor = await context.Doctors.FirstOrDefaultAsync(item => item.UserId == user.Id);

                if (doctor == null)
                {
                    var specialization = specializations.FirstOrDefault(item =>
                        string.Equals(item.EnName, doctorSpec.Specialization, StringComparison.OrdinalIgnoreCase))
                        ?? specializations[0];

                    doctor = new Doctor
                    {
                        UserId = user.Id,
                        SpecializationId = specialization.SpecializationId,
                        ConsultationFee = doctorSpec.Fee,
                        DoctorDegree = "MD",
                        EnName = doctorSpec.Name,
                        ArName = doctorSpec.Name,
                        EnDescription = doctorSpec.Bio,
                        ArDescription = doctorSpec.Bio,
                        CreationTime = stamp,
                        LastModificationTime = stamp,
                        DeleteStatusId = NotDeleted
                    };
                    context.Doctors.Add(doctor);
                    await context.SaveChangesAsync();
                }

                var clinicDoctor = await context.ClinicDoctors.FirstOrDefaultAsync(item =>
                    item.ClinicId == clinic.ClinicId && item.DoctorId == doctor.DoctorId && item.DeleteStatusId == NotDeleted);

                if (clinicDoctor == null)
                {
                    clinicDoctor = new ClinicDoctor
                    {
                        ClinicId = clinic.ClinicId,
                        DoctorId = doctor.DoctorId,
                        ConsultationDurationMinutes = SlotMinutes,
                        IsActive = true,
                        CreationTime = stamp,
                        LastModificationTime = stamp,
                        DeleteStatusId = NotDeleted
                    };
                    context.ClinicDoctors.Add(clinicDoctor);
                    await context.SaveChangesAsync();
                }

                await EnsureWorkingHours(context, clinicDoctor, stamp);
                await EnsureSlots(context, clinicDoctor, now, stamp);
            }
        }

        logger.LogInformation("Extra demo seed done ({Created} new clinic(s)). Re-running is safe.", created);
    }

    private static async Task<ApplicationUser?> GetOrCreateUser(
        UserManager<ApplicationUser> userManager, string email, string fullName, UserRolesEnum role)
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing != null)
            return existing;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName
        };

        var result = await userManager.CreateAsync(user, DemoDataSeeder.DemoPassword);
        if (!result.Succeeded)
            return null;

        await userManager.AddToRoleAsync(user, role.ToString());
        return user;
    }

    private static async Task EnsureWorkingHours(ApplicationDbContext context, ClinicDoctor clinicDoctor, DateTime stamp)
    {
        if (await context.WorkingHours.AnyAsync(item =>
                item.ClinicDoctorId == clinicDoctor.ClinicDoctorId && item.DeleteStatusId == NotDeleted))
            return;

        for (var day = DayOfWeek.Sunday; day <= DayOfWeek.Thursday; day++)
        {
            context.WorkingHours.Add(new WorkingHour
            {
                ClinicDoctorId = clinicDoctor.ClinicDoctorId,
                DayOfWeek = day,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(16, 0),
                CreationTime = stamp,
                LastModificationTime = stamp,
                DeleteStatusId = NotDeleted
            });
        }

        await context.SaveChangesAsync();
    }

    private static async Task EnsureSlots(ApplicationDbContext context, ClinicDoctor clinicDoctor, DateTime now, DateTime stamp)
    {
        var hours = await context.WorkingHours
            .Where(item => item.ClinicDoctorId == clinicDoctor.ClinicDoctorId && item.DeleteStatusId == NotDeleted)
            .ToListAsync();

        var existing = (await context.Slots
            .Where(item => item.ClinicDoctorId == clinicDoctor.ClinicDoctorId && item.SlotDateTime > now)
            .Select(item => item.SlotDateTime)
            .ToListAsync()).ToHashSet();

        for (var offset = 0; offset < SlotDays; offset++)
        {
            var date = now.Date.AddDays(offset);

            foreach (var hour in hours.Where(item => item.DayOfWeek == date.DayOfWeek))
            {
                var start = date.Add(hour.StartTime.ToTimeSpan());
                var end = date.Add(hour.EndTime.ToTimeSpan());

                while (start.AddMinutes(SlotMinutes) <= end)
                {
                    if (start > now && !existing.Contains(start))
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

                    start = start.AddMinutes(SlotMinutes);
                }
            }
        }

        await context.SaveChangesAsync();
    }
}
