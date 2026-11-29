using MediCare.Application.BackEnd.Dto.NotificationDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface INotificationAppService
{
    /// <summary>Notifications of the signed in user, newest first, with the unread count.</summary>
    Task<ResponseDto<NotificationFeedDto>> GetMyNotifications();

    /// <summary>Marks one of the signed in user's own notifications as read.</summary>
    Task<ResponseDto<bool>> MarkAsRead(int notificationId);

    /// <summary>Marks every unread notification of the signed in user as read.</summary>
    Task<ResponseDto<bool>> MarkAllAsRead();
}
