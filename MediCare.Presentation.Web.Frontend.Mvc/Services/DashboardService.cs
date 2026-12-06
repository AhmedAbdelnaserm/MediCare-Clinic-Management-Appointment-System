using System.Globalization;
using MediCare.Common.Enum;
using MediCare.Common.Helper;
using MediCare.Common.Helper;
using MediCare.Infrastructure.Repository.Context;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Dashboard;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Presentation.Web.Frontend.Mvc.Services;

/// <summary>
/// Read only aggregation for the four dashboards.
/// It talks to the DbContext directly (like AccountController already does) so the
/// dashboards stay a single read per panel instead of loading whole entity graphs.
/// </summary>
public class DashboardService : IDashboardService
{
    private static readonly int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    private static readonly Dictionary<int, (string Label, string Color)> StatusLookup = new()
    {
        [(int)AppointmentStatus.Confirmed] = ("Confirmed", "#16a34a"),
        [(int)AppointmentStatus.Cancelled] = ("Cancelled", "#ef4444"),
        [(int)AppointmentStatus.Completed] = ("Completed", "#2563eb"),
        [(int)AppointmentStatus.NoShow] = ("No Show", "#f59e0b")
    };

    private readonly ApplicationDbContext _db;

    public DashboardService(ApplicationDbContext db)
    {
        _db = db;
    }

    // =====================================================================
    // Super admin
    // =====================================================================
    public async Task<SuperAdminDashboardViewModel> GetSuperAdminAsync(int days = 30, CancellationToken cancellationToken = default)
    {
        days = days is 90 or 365 ? days : 30;

        var model = new SuperAdminDashboardViewModel
        {
            Days = days,
            RangeLabel = days switch
            {
                90 => "Last 90 Days",
                365 => "Last 12 Months",
                _ => "Last 30 Days"
            }
        };

        var clinicsCount = await _db.Clinics.CountAsync(c => c.DeleteStatusId == NotDeleted, cancellationToken);
        var doctorsCount = await _db.Doctors.CountAsync(d => d.DeleteStatusId == NotDeleted, cancellationToken);
        var patientsCount = await _db.Patients.CountAsync(p => p.DeleteStatusId == NotDeleted, cancellationToken);
        var appointmentsCount = await _db.Appointments.CountAsync(a => a.DeleteStatusId == NotDeleted, cancellationToken);

        model.Stats = new List<DashboardStatViewModel>
        {
            new() { Label = "Clinics", Value = clinicsCount.ToString("N0", CultureInfo.InvariantCulture), Icon = "clinic", Tone = "violet", LinkUrl = "/SuperAdmin/Clinics" },
            new() { Label = "Doctors", Value = doctorsCount.ToString("N0", CultureInfo.InvariantCulture), Icon = "stethoscope", Tone = "blue", LinkUrl = "/SuperAdmin/Doctors" },
            new() { Label = "Patients", Value = patientsCount.ToString("N0", CultureInfo.InvariantCulture), Icon = "users", Tone = "green", LinkUrl = "/SuperAdmin/Patients" },
            new() { Label = "Appointments", Value = appointmentsCount.ToString("N0", CultureInfo.InvariantCulture), Icon = "calendar", Tone = "orange", LinkUrl = "/SuperAdmin/Appointments" }
        };

        // ---- trend (selected window) ----
        var from = ClinicClock.Today.AddDays(-(days - 1));
        var to = ClinicClock.Today.AddDays(1);

        var starts = await _db.Appointments
            .Where(a => a.DeleteStatusId == NotDeleted && a.StartAt >= from && a.StartAt < to)
            .Select(a => a.StartAt)
            .ToListAsync(cancellationToken);

        var perDay = starts
            .GroupBy(date => date.Date)
            .ToDictionary(group => group.Key, group => group.Count());

        model.Trend = Enumerable.Range(0, days)
            .Select(offset =>
            {
                var day = from.AddDays(offset);

                return new DashboardSeriesPoint
                {
                    Label = day.ToString("MMM d", CultureInfo.InvariantCulture),
                    Value = perDay.TryGetValue(day, out var count) ? count : 0
                };
            })
            .ToList();

        // ---- status breakdown (all appointments) ----
        var statusGroups = await _db.Appointments
            .Where(a => a.DeleteStatusId == NotDeleted)
            .GroupBy(a => a.AppointmentStatusId)
            .Select(group => new { StatusId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        model.StatusTotal = appointmentsCount;
        model.StatusBreakdown = BuildStatusSlices(statusGroups.Select(g => (g.StatusId, g.Count)), appointmentsCount);

        // ---- recent clinics ----
        model.RecentClinics = await _db.Clinics
            .Where(c => c.DeleteStatusId == NotDeleted)
            .OrderByDescending(c => c.CreationTime)
            .Take(5)
            .Select(c => new DashboardClinicRowViewModel
            {
                Name = c.EnName,
                Location = c.Area.EnName,
                Doctors = c.ClinicDoctors.Count(cd => cd.IsActive && cd.DeleteStatusId == NotDeleted),
                Status = "Active"
            })
            .ToListAsync(cancellationToken);

        model.RecentClinics = model.RecentClinics
            .Select(row => new DashboardClinicRowViewModel
            {
                Name = string.IsNullOrWhiteSpace(row.Name) ? "Unnamed clinic" : row.Name,
                Location = string.IsNullOrWhiteSpace(row.Location) ? "-" : row.Location,
                Doctors = row.Doctors,
                Status = row.Status
            })
            .ToList();

        // ---- recent activity ----
        model.RecentActivity = await BuildRecentActivityAsync(cancellationToken);

        return model;
    }

    // =====================================================================
    // Clinic admin
    // =====================================================================
    public async Task<ClinicAdminDashboardViewModel> GetClinicAdminAsync(string? userId, CancellationToken cancellationToken = default)
    {
        var model = new ClinicAdminDashboardViewModel
        {
            DisplayName = await GetDisplayNameAsync(userId, cancellationToken)
        };


        if (string.IsNullOrWhiteSpace(userId))
            return model;

        var clinicId = await _db.ClinicStaffs
            .Where(staff => staff.UserId == userId && staff.DeleteStatusId == NotDeleted)
            .Select(staff => (int?)staff.ClinicId)
            .FirstOrDefaultAsync(cancellationToken);

        if (clinicId == null)
            return model;

        var clinic = await _db.Clinics
            .Where(c => c.ClinicId == clinicId && c.DeleteStatusId == NotDeleted)
            .Select(c => new { c.EnName, c.Address, AreaName = c.Area.EnName })
            .FirstOrDefaultAsync(cancellationToken);

        model.ClinicName = string.IsNullOrWhiteSpace(clinic?.EnName) ? "My clinic" : clinic!.EnName;
        model.ClinicAddress = string.IsNullOrWhiteSpace(clinic?.AreaName)
            ? clinic?.Address ?? string.Empty
            : $"{clinic!.AreaName} - {clinic.Address}";

        var dayStart = ClinicClock.Today;
        var dayEnd = dayStart.AddDays(1);

        var appointments = await _db.Appointments
            .Where(a => a.DeleteStatusId == NotDeleted
                        && a.StartAt >= dayStart
                        && a.StartAt < dayEnd
                        && a.Slot.ClinicDoctor.ClinicId == clinicId)
            .OrderBy(a => a.StartAt)
            .Select(a => new
            {
                a.StartAt,
                a.AppointmentStatusId,
                PatientName = a.Patient.User != null ? a.Patient.User.FullName : null,
                DoctorName = a.Slot.ClinicDoctor.Doctor.User != null ? a.Slot.ClinicDoctor.Doctor.User.FullName : null,
                Specialty = a.Slot.ClinicDoctor.Doctor.Specialization.EnName
            })
            .ToListAsync(cancellationToken);

        var doctorsInClinic = await _db.ClinicDoctors
            .CountAsync(cd => cd.ClinicId == clinicId && cd.IsActive && cd.DeleteStatusId == NotDeleted, cancellationToken);

        var patientsTotal = await _db.Appointments
            .Where(a => a.DeleteStatusId == NotDeleted && a.Slot.ClinicDoctor.ClinicId == clinicId)
            .Select(a => a.PatientId)
            .Distinct()
            .CountAsync(cancellationToken);

        var slotsToday = await _db.Slots
            .CountAsync(s => s.DeleteStatusId == NotDeleted
                             && s.SlotDateTime >= dayStart
                             && s.SlotDateTime < dayEnd
                             && s.ClinicDoctor.ClinicId == clinicId, cancellationToken);

        model.UtilizationPercent = slotsToday <= 0
            ? 0
            : Math.Min(100, appointments.Count * 100.0 / slotsToday);

        model.Stats = new List<DashboardStatViewModel>
        {
            new() { Label = "Appointments Today", Value = appointments.Count.ToString("N0", CultureInfo.InvariantCulture), Icon = "calendar-check", Tone = "violet" },
            new() { Label = "Doctors in Clinic", Value = doctorsInClinic.ToString("N0", CultureInfo.InvariantCulture), Icon = "stethoscope", Tone = "blue" },
            new() { Label = "Patients Total", Value = patientsTotal.ToString("N0", CultureInfo.InvariantCulture), Icon = "users", Tone = "green" },
            new() { Label = "Utilization", Value = $"{Math.Round(model.UtilizationPercent)}%", Icon = "activity", Tone = "orange" }
        };

        model.TodayAppointments = appointments
            .Select(a => new DashboardAppointmentViewModel
            {
                Time = a.StartAt.ToString("hh:mm tt", CultureInfo.InvariantCulture),
                PatientName = CleanName(a.PatientName),
                SubText = string.IsNullOrWhiteSpace(a.Specialty)
                    ? CleanName(a.DoctorName)
                    : a.Specialty,
                StatusLabel = StatusLabel(a.AppointmentStatusId),
                StatusTone = StatusTone(a.AppointmentStatusId),
                Highlight = a.AppointmentStatusId == (int)AppointmentStatus.Confirmed,
                Initials = Initials(CleanName(a.PatientName))
            })
            .ToList();

        return model;
    }

    // =====================================================================
    // Doctor
    // =====================================================================
    public async Task<DoctorDashboardViewModel> GetDoctorAsync(string? userId, CancellationToken cancellationToken = default)
    {
        var model = new DoctorDashboardViewModel
        {
            DisplayName = await GetDisplayNameAsync(userId, cancellationToken)
        };


        if (string.IsNullOrWhiteSpace(userId))
            return model;

        var doctor = await _db.Doctors
            .Where(d => d.UserId == userId && d.DeleteStatusId == NotDeleted)
            .Select(d => new
            {
                d.DoctorId,
                Specialty = d.Specialization.EnName,
                SpecialtyAr = d.Specialization.ArName
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (doctor == null)
            return model;

        model.Specialty = string.IsNullOrWhiteSpace(doctor.Specialty) ? doctor.SpecialtyAr : doctor.Specialty;

        var clinicName = await _db.ClinicDoctors
            .Where(cd => cd.DoctorId == doctor.DoctorId && cd.IsActive && cd.DeleteStatusId == NotDeleted)
            .Select(cd => cd.Clinic.EnName)
            .FirstOrDefaultAsync(cancellationToken);

        model.ClinicName = clinicName ?? string.Empty;

        var dayStart = ClinicClock.Today;
        var dayEnd = dayStart.AddDays(1);

        var appointments = await _db.Appointments
            .Where(a => a.DeleteStatusId == NotDeleted
                        && a.StartAt >= dayStart
                        && a.StartAt < dayEnd
                        && a.Slot.ClinicDoctor.DoctorId == doctor.DoctorId)
            .OrderBy(a => a.StartAt)
            .Select(a => new
            {
                a.StartAt,
                a.AppointmentStatusId,
                PatientName = a.Patient.User != null ? a.Patient.User.FullName : null,
                ClinicName = a.Slot.ClinicDoctor.Clinic.EnName
            })
            .ToListAsync(cancellationToken);

        var completed = appointments.Count(a => a.AppointmentStatusId == (int)AppointmentStatus.Completed);
        var cancelled = appointments.Count(a => a.AppointmentStatusId == (int)AppointmentStatus.Cancelled);
        var noShow = appointments.Count(a => a.AppointmentStatusId == (int)AppointmentStatus.NoShow);

        model.Stats = new List<DashboardStatViewModel>
        {
            new() { Label = "Today's Appointments", Value = appointments.Count.ToString("N0", CultureInfo.InvariantCulture), Icon = "calendar", Tone = "violet" },
            new() { Label = "Completed today", Value = completed.ToString("N0", CultureInfo.InvariantCulture), Icon = "check", Tone = "green" },
            new() { Label = "Cancelled today", Value = cancelled.ToString("N0", CultureInfo.InvariantCulture), Icon = "x", Tone = "red" },
            new() { Label = "No show today", Value = noShow.ToString("N0", CultureInfo.InvariantCulture), Icon = "hourglass", Tone = "orange" }
        };

        model.TodaySchedule = appointments
            .Select(a => new DashboardAppointmentViewModel
            {
                Time = a.StartAt.ToString("hh:mm tt", CultureInfo.InvariantCulture),
                PatientName = CleanName(a.PatientName),
                SubText = string.IsNullOrWhiteSpace(a.ClinicName) ? model.Specialty : a.ClinicName,
                StatusLabel = StatusLabel(a.AppointmentStatusId),
                StatusTone = StatusTone(a.AppointmentStatusId),
                Highlight = a.AppointmentStatusId == (int)AppointmentStatus.Confirmed,
                Initials = Initials(CleanName(a.PatientName))
            })
            .ToList();

        model.StatusTotal = appointments.Count;
        model.StatusBreakdown = BuildStatusSlices(
            appointments.GroupBy(a => a.AppointmentStatusId).Select(g => (g.Key, g.Count())),
            appointments.Count);

        return model;
    }

    // =====================================================================
    // Patient
    // =====================================================================
    public async Task<PatientDashboardViewModel> GetPatientAsync(string? userId, CancellationToken cancellationToken = default)
    {
        var model = new PatientDashboardViewModel
        {
            DisplayName = await GetDisplayNameAsync(userId, cancellationToken)
        };


        if (string.IsNullOrWhiteSpace(userId))
            return model;

        var patientId = await _db.Patients
            .Where(p => p.UserId == userId && p.DeleteStatusId == NotDeleted)
            .Select(p => (int?)p.PatientId)
            .FirstOrDefaultAsync(cancellationToken);

        if (patientId == null)
            return model;

        var now = ClinicClock.Now;

        var upcoming = await _db.Appointments
            .Where(a => a.DeleteStatusId == NotDeleted
                        && a.PatientId == patientId
                        && a.StartAt >= now
                        && a.AppointmentStatusId != (int)AppointmentStatus.Cancelled)
            .OrderBy(a => a.StartAt)
            .Select(a => new
            {
                a.AppointmentId,
                a.StartAt,
                a.AppointmentStatusId,
                DoctorName = a.Slot.ClinicDoctor.Doctor.User != null ? a.Slot.ClinicDoctor.Doctor.User.FullName : null,
                Specialty = a.Slot.ClinicDoctor.Doctor.Specialization.EnName,
                ClinicName = a.Slot.ClinicDoctor.Clinic.EnName
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (upcoming != null)
        {
            var doctorName = CleanName(upcoming.DoctorName);

            model.Upcoming = new DashboardUpcomingAppointmentViewModel
            {
                AppointmentId = upcoming.AppointmentId,
                DoctorName = doctorName.StartsWith("Dr", StringComparison.OrdinalIgnoreCase) ? doctorName : $"Dr. {doctorName}",
                Specialty = string.IsNullOrWhiteSpace(upcoming.Specialty) ? "Consultation" : upcoming.Specialty,
                ClinicName = string.IsNullOrWhiteSpace(upcoming.ClinicName) ? "-" : upcoming.ClinicName,
                DateText = upcoming.StartAt.ToString("ddd, MMM d", CultureInfo.InvariantCulture),
                TimeText = upcoming.StartAt.ToString("hh:mm tt", CultureInfo.InvariantCulture),
                StatusLabel = StatusLabel(upcoming.AppointmentStatusId),
                StatusTone = StatusTone(upcoming.AppointmentStatusId),
                Initials = Initials(doctorName)
            };
        }

        model.MedicalRecordsCount = await _db.MedicalRecords
            .CountAsync(m => m.PatientId == patientId && m.DeleteStatusId == NotDeleted, cancellationToken);

        model.PrescriptionsCount = await _db.Prescriptions
            .CountAsync(p => p.DeleteStatusId == NotDeleted && p.MedicalRecord.PatientId == patientId, cancellationToken);

        model.VisitsCount = await _db.Appointments
            .CountAsync(a => a.DeleteStatusId == NotDeleted
                             && a.PatientId == patientId
                             && a.AppointmentStatusId == (int)AppointmentStatus.Completed, cancellationToken);

        return model;
    }

    // =====================================================================
    // Helpers
    // =====================================================================
    private async Task<List<DashboardActivityViewModel>> BuildRecentActivityAsync(CancellationToken cancellationToken)
    {
        var entries = new List<(DateTime When, string Text, string Tone)>();

        var clinics = await _db.Clinics
            .Where(c => c.DeleteStatusId == NotDeleted)
            .OrderByDescending(c => c.CreationTime)
            .Take(3)
            .Select(c => new { c.EnName, c.CreationTime })
            .ToListAsync(cancellationToken);

        entries.AddRange(clinics.Select(c => (c.CreationTime, $"New clinic added: {Fallback(c.EnName, "clinic")}", "violet")));

        var doctors = await _db.Doctors
            .Where(d => d.DeleteStatusId == NotDeleted)
            .OrderByDescending(d => d.CreationTime)
            .Take(3)
            .Select(d => new { Name = d.User.FullName, d.CreationTime })
            .ToListAsync(cancellationToken);

        entries.AddRange(doctors.Select(d => (d.CreationTime, $"Doctor account created: {CleanName(d.Name)}", "blue")));

        var patients = await _db.Patients
            .Where(p => p.DeleteStatusId == NotDeleted)
            .OrderByDescending(p => p.CreationTime)
            .Take(3)
            .Select(p => new { Name = p.User != null ? p.User.FullName : null, p.CreationTime })
            .ToListAsync(cancellationToken);

        entries.AddRange(patients.Select(p => (p.CreationTime, $"Patient registered: {CleanName(p.Name)}", "orange")));

        var appointments = await _db.Appointments
            .Where(a => a.DeleteStatusId == NotDeleted)
            .OrderByDescending(a => a.CreationTime)
            .Take(3)
            .Select(a => new
            {
                Name = a.Patient.User != null ? a.Patient.User.FullName : null,
                a.CreationTime
            })
            .ToListAsync(cancellationToken);

        entries.AddRange(appointments.Select(a => (a.CreationTime, $"Appointment booked for {CleanName(a.Name)}", "green")));

        return entries
            .Where(entry => entry.When != default)
            .OrderByDescending(entry => entry.When)
            .Take(6)
            .Select(entry => new DashboardActivityViewModel
            {
                Text = entry.Text,
                When = RelativeTime(entry.When),
                Tone = entry.Tone
            })
            .ToList();
    }

    private async Task<string> GetDisplayNameAsync(string? userId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return "MediCare User";

        var name = await _db.Users
            .Where(user => user.Id == userId)
            .Select(user => user.FullName ?? user.UserName)
            .FirstOrDefaultAsync(cancellationToken);

        return CleanName(name);
    }

    private static List<DashboardStatusSlice> BuildStatusSlices(
        IEnumerable<(int StatusId, int Count)> groups,
        int total)
    {
        var lookup = groups.ToDictionary(group => group.StatusId, group => group.Count);

        return StatusLookup
            .OrderBy(pair => pair.Key)
            .Select(pair =>
            {
                var count = lookup.TryGetValue(pair.Key, out var value) ? value : 0;

                return new DashboardStatusSlice
                {
                    Label = pair.Value.Label,
                    Color = pair.Value.Color,
                    Count = count,
                    Percent = total <= 0 ? 0 : Math.Round(count * 100.0 / total, 1)
                };
            })
            .ToList();
    }

    private static string StatusLabel(int statusId) =>
        StatusLookup.TryGetValue(statusId, out var status) ? status.Label : "Pending";

    private static string StatusTone(int statusId) => statusId switch
    {
        (int)AppointmentStatus.Confirmed => "confirmed",
        (int)AppointmentStatus.Completed => "completed",
        (int)AppointmentStatus.Cancelled => "cancelled",
        (int)AppointmentStatus.NoShow => "noshow",
        _ => "muted"
    };

    private static string CleanName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? "MediCare User" : name.Trim();

    private static string Fallback(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private static string Initials(string name)
    {
        var parts = name
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .ToList();

        if (parts.Count == 0)
            return "MC";

        return string.Concat(parts.Select(part => char.ToUpperInvariant(part[0])));
    }

    private static string RelativeTime(DateTime when)
    {
        var diff = ClinicClock.Now - ClinicClock.FromUtc(when);

        if (diff.TotalMinutes < 1)
            return "just now";

        if (diff.TotalMinutes < 60)
            return $"{(int)diff.TotalMinutes} minutes ago";

        if (diff.TotalHours < 24)
            return $"{(int)diff.TotalHours} hours ago";

        if (diff.TotalDays < 30)
            return $"{(int)diff.TotalDays} days ago";

        return when.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
    }
}
