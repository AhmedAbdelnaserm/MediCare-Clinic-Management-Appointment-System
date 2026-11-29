using MediCare.Core.Entity.Entity;
using MediCare.Infrastructure.Repository.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;

namespace MediCare.Presentation.Web.Frontend.Mvc.Services;

/// <summary>SMTP settings, bound from appsettings ("Smtp" section) or user-secrets.
/// No credentials live in code; when Host is empty the email is written to the
/// application log instead of being sent, so development still works.</summary>
public class SmtpSettings
{
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public bool EnableSsl { get; set; } = true;

    public string UserName { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "MediCare";
}

public interface IEmailSender
{
    Task<bool> SendAsync(string toEmail, string subject, string body);
}

public class SmtpEmailSender : IEmailSender
{
    private readonly SmtpSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<SmtpSettings> settings, ILogger<SmtpEmailSender> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<bool> SendAsync(string toEmail, string subject, string body)
    {
        if (string.IsNullOrWhiteSpace(_settings.Host))
        {
            // No SMTP configured yet: keep the flow usable in development by
            // writing the email to the log instead of sending it.
            _logger.LogWarning("SMTP is not configured. Email to {To} | {Subject} | {Body}", toEmail, subject, body);
            return true;
        }

        try
        {
            var fromAddress = string.IsNullOrWhiteSpace(_settings.FromAddress)
                ? _settings.UserName
                : _settings.FromAddress;

            using var message = new MailMessage
            {
                From = new MailAddress(fromAddress, _settings.FromName),
                Subject = subject,
                Body = body,
                IsBodyHtml = false
            };

            message.To.Add(toEmail);

#pragma warning disable SYSLIB0014 // SmtpClient is kept to avoid a new package dependency
            using var client = new SmtpClient(_settings.Host, _settings.Port)
            {
                EnableSsl = _settings.EnableSsl
            };

            if (!string.IsNullOrWhiteSpace(_settings.UserName))
                client.Credentials = new NetworkCredential(_settings.UserName, _settings.Password);

            await client.SendMailAsync(message);
#pragma warning restore SYSLIB0014

            return true;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Sending an email to {To} failed", toEmail);
            return false;
        }
    }
}

public record EmailSendResult(bool Success, string? Error, int RetryAfterSeconds);

public record EmailVerifyResult(bool Success, string? Error);

/// <summary>Creates and checks one-time email codes. Codes are stored hashed
/// (SHA-256), expire quickly, work once, and lock after a few wrong guesses.</summary>
public interface IEmailVerificationService
{
    Task<EmailSendResult> SendCodeAsync(string email, string purpose);

    Task<EmailVerifyResult> VerifyCodeAsync(string email, string purpose, string code);

    Task<int> GetResendCooldownSecondsAsync(string email, string purpose);
}

public class EmailVerificationService : IEmailVerificationService
{
    // Chosen values: 6 digits, valid 5 minutes (emails can take a minute or two
    // to arrive), one resend per 60 seconds, 5 wrong tries before the code dies.
    public const int CodeLifetimeMinutes = 5;
    public const int ResendCooldownSeconds = 60;
    public const int MaxFailedAttempts = 5;

    public const string PurposeRegistration = "Registration";
    public const string PurposePasswordReset = "PasswordReset";

    private readonly ApplicationDbContext _context;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<EmailVerificationService> _logger;

    public EmailVerificationService(
        ApplicationDbContext context,
        IEmailSender emailSender,
        ILogger<EmailVerificationService> logger)
    {
        _context = context;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task<EmailSendResult> SendCodeAsync(string email, string purpose)
    {
        email = NormalizeEmail(email);

        var now = DateTime.UtcNow;

        var last = await _context.EmailVerificationCodes
            .Where(code => code.Email == email && code.Purpose == purpose)
            .OrderByDescending(code => code.CreationTime)
            .FirstOrDefaultAsync();

        if (last != null)
        {
            var elapsed = (now - last.CreationTime).TotalSeconds;

            if (elapsed < ResendCooldownSeconds)
            {
                var wait = (int)Math.Ceiling(ResendCooldownSeconds - elapsed);
                return new EmailSendResult(false, $"Please wait {wait} second(s) before asking for a new code.", wait);
            }
        }

        // Older unconsumed codes for this email are dead the moment a new one goes out.
        var open = await _context.EmailVerificationCodes
            .Where(code => code.Email == email && code.Purpose == purpose && code.ConsumedAtUtc == null)
            .ToListAsync();

        foreach (var code in open)
            code.ConsumedAtUtc = now;

        var plainCode = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

        _context.EmailVerificationCodes.Add(new EmailVerificationCode
        {
            Email = email,
            Purpose = purpose,
            CodeHash = Hash(email, plainCode),
            ExpiresAtUtc = now.AddMinutes(CodeLifetimeMinutes),
            FailedAttempts = 0,
            CreationTime = now,
            LastModificationTime = now
        });

        await _context.SaveChangesAsync();

        var (subject, body) = purpose == PurposePasswordReset
            ? ("Your MediCare password reset code",
               $"Your MediCare password reset code is: {plainCode}\n\n" +
               $"It is valid for {CodeLifetimeMinutes} minutes. If you did not ask to reset your password, ignore this email; your password stays as it is.")
            : ("Your MediCare verification code",
               $"Your MediCare verification code is: {plainCode}\n\n" +
               $"It is valid for {CodeLifetimeMinutes} minutes. If you did not create this account, ignore this email.");

        var sent = await _emailSender.SendAsync(email, subject, body);

        if (!sent)
            return new EmailSendResult(false, "The email could not be sent. Check the SMTP settings and try again.", 0);

        return new EmailSendResult(true, null, 0);
    }

    public async Task<EmailVerifyResult> VerifyCodeAsync(string email, string purpose, string code)
    {
        email = NormalizeEmail(email);
        code = (code ?? string.Empty).Trim();

        if (code.Length == 0)
            return new EmailVerifyResult(false, "Enter the code from the email.");

        var now = DateTime.UtcNow;

        var record = await _context.EmailVerificationCodes
            .Where(item => item.Email == email && item.Purpose == purpose && item.ConsumedAtUtc == null)
            .OrderByDescending(item => item.CreationTime)
            .FirstOrDefaultAsync();

        if (record == null)
            return new EmailVerifyResult(false, "No code was sent to this email. Ask for a new one.");

        if (record.ExpiresAtUtc <= now)
            return new EmailVerifyResult(false, "This code has expired. Ask for a new one.");

        if (record.FailedAttempts >= MaxFailedAttempts)
        {
            record.ConsumedAtUtc = now;
            await _context.SaveChangesAsync();
            return new EmailVerifyResult(false, "Too many wrong tries. Ask for a new code.");
        }

        if (!string.Equals(record.CodeHash, Hash(email, code), StringComparison.Ordinal))
        {
            record.FailedAttempts++;
            await _context.SaveChangesAsync();
            return new EmailVerifyResult(false, "The code is not correct.");
        }

        record.ConsumedAtUtc = now;
        await _context.SaveChangesAsync();

        return new EmailVerifyResult(true, null);
    }

    public async Task<int> GetResendCooldownSecondsAsync(string email, string purpose)
    {
        email = NormalizeEmail(email);

        var last = await _context.EmailVerificationCodes
            .Where(code => code.Email == email && code.Purpose == purpose)
            .OrderByDescending(code => code.CreationTime)
            .Select(code => (DateTime?)code.CreationTime)
            .FirstOrDefaultAsync();

        if (last == null)
            return 0;

        var remaining = ResendCooldownSeconds - (DateTime.UtcNow - last.Value).TotalSeconds;

        return remaining > 0 ? (int)Math.Ceiling(remaining) : 0;
    }

    public static string NormalizeEmail(string email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    private static string Hash(string email, string code)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{email}:{code}"));
        return Convert.ToHexString(bytes);
    }
}
