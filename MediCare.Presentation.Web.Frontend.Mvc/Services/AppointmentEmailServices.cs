using MediCare.Common.Enum;
using MediCare.Common.Helper;
using MediCare.Core.Entity.Entity;
using MediCare.Infrastructure.Repository.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MediCare.Presentation.Web.Frontend.Mvc.Services;

/// <summary>Reminder scheduler settings, bound from appsettings ("Reminders").
/// The check runs inside the web app itself, no paid service or external cron
/// needed, but it only runs while the app is up.</summary>
public class ReminderSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>How often the app looks for appointments that need a reminder.</summary>
    public int IntervalSeconds { get; set; } = 60;

    /// <summary>Send the reminder when the appointment starts within this many minutes.</summary>
    public int WindowMinutes { get; set; } = 120;
}

/// <summary>Appointment lifecycle emails: booking confirmation, reschedule and
/// cancellation notices, and the due reminders. Every method is no-throw: an
/// email problem must never break a booking.</summary>
public interface IAppointmentEmailService
{
    Task SendBookingConfirmationAsync(int appointmentId);

    Task SendRescheduleNoticeAsync(int appointmentId);

    Task SendCancellationNoticeAsync(int appointmentId, string? reason);

    /// <summary>Sends reminders for confirmed appointments starting inside the
    /// configured window that were not reminded yet. Returns how many went out.</summary>
    Task<int> SendDueRemindersAsync();
}

public class AppointmentEmailService : IAppointmentEmailService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    private enum NoticeKind { Confirmation, Reschedule, Cancellation, Reminder }

    private readonly ApplicationDbContext _context;
    private readonly IEmailSender _emailSender;
    private readonly IOptions<ReminderSettings> _settings;
    private readonly ILogger<AppointmentEmailService> _logger;

    public AppointmentEmailService(
        ApplicationDbContext context,
        IEmailSender emailSender,
        IOptions<ReminderSettings> settings,
        ILogger<AppointmentEmailService> logger)
    {
        _context = context;
        _emailSender = emailSender;
        _settings = settings;
        _logger = logger;
    }

    public Task SendBookingConfirmationAsync(int appointmentId)
        => SendSafely(appointmentId, NoticeKind.Confirmation, null);

    public Task SendRescheduleNoticeAsync(int appointmentId)
        => SendSafely(appointmentId, NoticeKind.Reschedule, null);

    public Task SendCancellationNoticeAsync(int appointmentId, string? reason)
        => SendSafely(appointmentId, NoticeKind.Cancellation, reason);

    public async Task<int> SendDueRemindersAsync()
    {
        var window = TimeSpan.FromMinutes(Math.Max(15, _settings.Value.WindowMinutes));
        var now = ClinicClock.Now;
        var until = now.Add(window);

        var due = await DueQuery()
            .Where(appointment => appointment.StartAt > now && appointment.StartAt <= until)
            .OrderBy(appointment => appointment.StartAt)
            .Take(50)
            .ToListAsync();

        var sentCount = 0;

        foreach (var appointment in due)
        {
            try
            {
                await SendForAppointment(appointment, NoticeKind.Reminder, null);

                appointment.ReminderSentAtUtc = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                sentCount++;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Reminder for appointment {AppointmentId} failed", appointment.AppointmentId);
            }
        }

        return sentCount;
    }

    private IQueryable<Appointment> DueQuery()
    {
        return _context.Appointments
            .Include(appointment => appointment.Patient).ThenInclude(patient => patient!.User)
            .Include(appointment => appointment.Slot).ThenInclude(slot => slot.ClinicDoctor).ThenInclude(cd => cd.Doctor).ThenInclude(doctor => doctor.User)
            .Include(appointment => appointment.Slot).ThenInclude(slot => slot.ClinicDoctor).ThenInclude(cd => cd.Clinic)
            .Where(appointment => appointment.AppointmentStatusId == (int)AppointmentStatus.Confirmed
                                  && appointment.ReminderSentAtUtc == null
                                  && appointment.DeleteStatusId == NotDeleted);
    }

    private async Task SendSafely(int appointmentId, NoticeKind kind, string? reason)
    {
        try
        {
            var appointment = await DueQuery()
                .FirstOrDefaultAsync(item => item.AppointmentId == appointmentId);

            // Cancelled appointments still need their email: DueQuery filters to
            // Confirmed only, so load without the status filter as a fallback.
            if (appointment == null)
            {
                appointment = await _context.Appointments
                    .Include(item => item.Patient).ThenInclude(patient => patient!.User)
                    .Include(item => item.Slot).ThenInclude(slot => slot.ClinicDoctor).ThenInclude(cd => cd.Doctor).ThenInclude(doctor => doctor.User)
                    .Include(item => item.Slot).ThenInclude(slot => slot.ClinicDoctor).ThenInclude(cd => cd.Clinic)
                    .FirstOrDefaultAsync(item => item.AppointmentId == appointmentId
                                                 && item.DeleteStatusId == NotDeleted);
            }

            if (appointment == null)
                return;

            await SendForAppointment(appointment, kind, reason);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Appointment email for {AppointmentId} failed", appointmentId);
        }
    }

    private async Task SendForAppointment(Appointment appointment, NoticeKind kind, string? reason)
    {
        var (patientBody, doctorBody) = kind switch
        {
            NoticeKind.Confirmation => BookingConfirmation(appointment),
            NoticeKind.Reschedule => RescheduleNotice(appointment),
            NoticeKind.Reminder => Reminder(appointment),
            _ => CancellationNotice(appointment, reason)
        };

        var patientEmail = appointment.Patient?.User?.Email;
        var patientName = Name(appointment.Patient?.User?.FullName ?? appointment.Patient?.Name, "there");

        if (!string.IsNullOrWhiteSpace(patientEmail))
        {
            await _emailSender.SendAsync(
                patientEmail,
                Subject(kind, patientSide: true),
                $"Hello {patientName},\n\n{patientBody}\n\nMediCare");
        }

        var doctorEmail = appointment.Slot?.ClinicDoctor?.Doctor?.User?.Email;
        var doctorName = Name(appointment.Slot?.ClinicDoctor?.Doctor?.User?.FullName, "Doctor");

        if (!string.IsNullOrWhiteSpace(doctorEmail))
        {
            await _emailSender.SendAsync(
                doctorEmail,
                Subject(kind, patientSide: false),
                $"Hello Dr. {doctorName},\n\n{doctorBody}\n\nMediCare");
        }
    }

    private static string Subject(NoticeKind kind, bool patientSide)
    {
        return kind switch
        {
            NoticeKind.Confirmation => patientSide ? "Your MediCare appointment is confirmed" : "New booking at your clinic",
            NoticeKind.Reschedule => patientSide ? "Your MediCare appointment moved" : "An appointment was rescheduled",
            NoticeKind.Reminder => patientSide ? "Reminder: your appointment is coming up" : "Reminder: an appointment is coming up",
            _ => patientSide ? "Your MediCare appointment was cancelled" : "An appointment was cancelled"
        };
    }

    private (string Patient, string Doctor) BookingConfirmation(Appointment appointment)
    {
        var when = When(appointment);
        var doctor = Name(appointment.Slot?.ClinicDoctor?.Doctor?.User?.FullName, "your doctor");
        var clinic = Name(appointment.Slot?.ClinicDoctor?.Clinic?.EnName, "the clinic");
        var patient = Name(appointment.Patient?.User?.FullName ?? appointment.Patient?.Name, "A patient");

        return (
            $"Your appointment with Dr. {doctor} at {clinic} is confirmed for {when}.\n" +
            "If you cannot make it, please reschedule or cancel from your appointments page.",
            $"{patient} booked a visit with you on {when}.");
    }

    private (string Patient, string Doctor) RescheduleNotice(Appointment appointment)
    {
        var when = When(appointment);
        var doctor = Name(appointment.Slot?.ClinicDoctor?.Doctor?.User?.FullName, "your doctor");
        var patient = Name(appointment.Patient?.User?.FullName ?? appointment.Patient?.Name, "A patient");

        return (
            $"Your appointment with Dr. {doctor} was moved to {when}.",
            $"{patient} moved their visit with you to {when}.");
    }

    private (string Patient, string Doctor) CancellationNotice(Appointment appointment, string? reason)
    {
        var when = When(appointment);
        var doctor = Name(appointment.Slot?.ClinicDoctor?.Doctor?.User?.FullName, "your doctor");
        var patient = Name(appointment.Patient?.User?.FullName ?? appointment.Patient?.Name, "A patient");
        var why = string.IsNullOrWhiteSpace(reason) ? string.Empty : $"\nReason: {reason}";

        return (
            $"Your appointment with Dr. {doctor} on {when} was cancelled.{why}\n" +
            "You can book another day from your appointments page.",
            $"The visit of {patient} on {when} was cancelled.{why}");
    }

    private (string Patient, string Doctor) Reminder(Appointment appointment)
    {
        var when = When(appointment);
        var doctor = Name(appointment.Slot?.ClinicDoctor?.Doctor?.User?.FullName, "your doctor");
        var clinic = Name(appointment.Slot?.ClinicDoctor?.Clinic?.EnName, "the clinic");
        var patient = Name(appointment.Patient?.User?.FullName ?? appointment.Patient?.Name, "A patient");

        return (
            $"This is a reminder for your appointment with Dr. {doctor} at {clinic} on {when}.\n" +
            "Please arrive a few minutes early.",
            $"Reminder: {patient} has a visit with you on {when}.");
    }

    private static string When(Appointment appointment)
        => appointment.StartAt.ToString("dddd, d MMMM yyyy 'at' hh:mm tt");

    private static string Name(string? value, string fallback)
        => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}

/// <summary>Runs inside the web app and sends the appointment reminders. One
/// pass every Reminders:IntervalSeconds; a pass sends every confirmed,
/// not-yet-reminded appointment that starts within Reminders:WindowMinutes.
/// Stops and retries cleanly on errors, and pauses when Enabled is false.</summary>
public class AppointmentReminderService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<ReminderSettings> _settings;
    private readonly ILogger<AppointmentReminderService> _logger;

    public AppointmentReminderService(
        IServiceScopeFactory scopeFactory,
        IOptions<ReminderSettings> settings,
        ILogger<AppointmentReminderService> logger)
    {
        _scopeFactory = scopeFactory;
        _settings = settings;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var interval = Math.Max(15, _settings.Value.IntervalSeconds);

            try
            {
                if (_settings.Value.Enabled)
                {
                    using var scope = _scopeFactory.CreateScope();

                    var emails = scope.ServiceProvider.GetRequiredService<IAppointmentEmailService>();

                    var sent = await emails.SendDueRemindersAsync();

                    if (sent > 0)
                        _logger.LogInformation("Sent {Count} appointment reminder(s)", sent);
                }
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "The appointment reminder pass failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(interval), stoppingToken);
        }
    }
}
