using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IUnitOfWork;
using MediCare.IApplication.BackEnd.IAppService;

namespace MediCare.Application.BackEnd.AppService;

public class NotificationPublisher : INotificationPublisher
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    private readonly IUnitOfWork _unitOfWork;

    public NotificationPublisher(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task PublishAsync(
        string? userId,
        string title,
        string body,
        string? url = null,
        string icon = "bell",
        string tone = "blue",
        string category = "system")
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(title))
            return;

        await _unitOfWork.NotificationRepository.CreateAsync(new Notification
        {
            UserId = userId!,
            Title = title.Trim(),
            Body = (body ?? string.Empty).Trim(),
            Url = string.IsNullOrWhiteSpace(url) ? null : url.Trim(),
            Icon = string.IsNullOrWhiteSpace(icon) ? "bell" : icon,
            Tone = string.IsNullOrWhiteSpace(tone) ? "blue" : tone,
            Category = string.IsNullOrWhiteSpace(category) ? "system" : category,
            IsRead = false,
            CreationTime = DateTime.UtcNow,
            CreatorUserId = userId,
            DeleteStatusId = NotDeleted
        });
    }
}
