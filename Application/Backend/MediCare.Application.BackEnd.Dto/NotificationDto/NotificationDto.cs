namespace MediCare.Application.BackEnd.Dto.NotificationDto;

public class NotificationFeedDto
{
    public List<NotificationDto> Items { get; set; } = new();

    /// <summary>Unread rows of this user. Read state is stored on the row itself.</summary>
    public int UnreadCount { get; set; }
}

public class NotificationDto
{
    public int NotificationId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public string Icon { get; set; } = "bell";

    public string Tone { get; set; } = "blue";

    public string Category { get; set; } = "system";

    public bool IsRead { get; set; }

    public DateTime At { get; set; }

    public string? Url { get; set; }
}
