namespace MediCare.IApplication.BackEnd.IAppService;

/// <summary>
/// Writes one notification row for one user. The caller owns the unit of work, so
/// the row lands in the same save as the change that caused it.
/// </summary>
public interface INotificationPublisher
{
    Task PublishAsync(
        string? userId,
        string title,
        string body,
        string? url = null,
        string icon = "bell",
        string tone = "blue",
        string category = "system");
}
