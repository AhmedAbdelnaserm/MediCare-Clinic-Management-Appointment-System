using MediCare.Core.Entity.Base;

namespace MediCare.Core.Entity.Entity;

/// <summary>
/// One notification for one user. The row is owned by the user it belongs to, so
/// a query can always be scoped by UserId and a user can only read or mark their
/// own rows.
/// </summary>
public class Notification : BaseEntity
{
    public int NotificationId { get; set; }

    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;

    public string? Url { get; set; }

    public string Icon { get; set; } = "bell";

    public string Tone { get; set; } = "blue";

    /// <summary>appointment | record | system</summary>
    public string Category { get; set; } = "system";

    public bool IsRead { get; set; }

    public DateTime? ReadAtUtc { get; set; }
}
