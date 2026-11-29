using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.NotificationDto;
using MediCare.Application.BackEnd.Localization;
using MediCare.Common.Dto;
using MediCare.Common.Enum;
using MediCare.Common.Interface;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IUnitOfWork;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.Extensions.Logging;

namespace MediCare.Application.BackEnd.AppService;

/// <summary>
/// Reads and updates the signed in user's notification rows. Every query is
/// scoped by the user id from the session, so a user can only see and mark their
/// own notifications, whatever id arrives from the browser.
/// </summary>
public class NotificationAppService : BaseAppService, INotificationAppService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    private const int MaxItems = 20;

    public NotificationAppService(
        IMapper mapper,
        ILocalizationService localization,
        ILogger<NotificationAppService> logger,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
        : base(mapper, localization, logger, unitOfWork, currentUser)
    {
    }

    public async Task<ResponseDto<NotificationFeedDto>> GetMyNotifications()
    {
        var response = new ResponseDto<NotificationFeedDto>();

        var userId = CurrentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId))
            return response.GetErrorResponse(Localization.InvalidData);

        var items = await UnitOfWork.NotificationRepository.GetForUser(userId!, MaxItems);

        var feed = new NotificationFeedDto
        {
            Items = items.Select(MapToDto).ToList(),
            UnreadCount = await UnitOfWork.NotificationRepository.CountUnread(userId!)
        };

        return response.GetSuccessResponse(feed, Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<bool>> MarkAsRead(int notificationId)
    {
        var response = new ResponseDto<bool>();

        var userId = CurrentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId) || notificationId <= default(int))
            return response.GetErrorResponse(Localization.InvalidData);

        var notification = await UnitOfWork.NotificationRepository.GetForUser(notificationId, userId!);

        if (notification == null)
            return response.GetErrorResponse("This notification was not found.");

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = DateTime.UtcNow;
            notification.LastModificationTime = DateTime.UtcNow;
            notification.LastModifierUserId = userId;

            UnitOfWork.NotificationRepository.Update(notification);

            await UnitOfWork.Commit();
        }

        return response.GetSuccessResponse(true, "Marked as read.");
    }

    public async Task<ResponseDto<bool>> MarkAllAsRead()
    {
        var response = new ResponseDto<bool>();

        var userId = CurrentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId))
            return response.GetErrorResponse(Localization.InvalidData);

        var unread = await UnitOfWork.NotificationRepository.GetUnreadForUser(userId!);

        if (unread.Count == 0)
            return response.GetSuccessResponse(true, "Nothing to mark.");

        foreach (var notification in unread)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = DateTime.UtcNow;
            notification.LastModificationTime = DateTime.UtcNow;
            notification.LastModifierUserId = userId;
        }

        UnitOfWork.NotificationRepository.UpdateList(unread);

        await UnitOfWork.Commit();

        return response.GetSuccessResponse(true, "All notifications marked as read.");
    }

    private static NotificationDto MapToDto(Notification notification)
    {
        return new NotificationDto
        {
            NotificationId = notification.NotificationId,
            Title = notification.Title,
            Body = notification.Body,
            Icon = notification.Icon,
            Tone = notification.Tone,
            Category = notification.Category,
            IsRead = notification.IsRead,
            At = notification.CreationTime,
            Url = notification.Url
        };
    }
}
