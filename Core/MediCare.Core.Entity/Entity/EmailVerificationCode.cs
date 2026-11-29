using MediCare.Core.Entity.Base;
using System.ComponentModel.DataAnnotations;

namespace MediCare.Core.Entity.Entity;

/// <summary>One email verification code: a hashed 6-digit code with a short
/// life, single use, and a limit on wrong guesses.</summary>
public class EmailVerificationCode : BaseEntity
{
    public int EmailVerificationCodeId { get; set; }

    [MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(40)]
    public string Purpose { get; set; } = string.Empty;

    [MaxLength(128)]
    public string CodeHash { get; set; } = string.Empty;

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? ConsumedAtUtc { get; set; }

    public int FailedAttempts { get; set; }
}
