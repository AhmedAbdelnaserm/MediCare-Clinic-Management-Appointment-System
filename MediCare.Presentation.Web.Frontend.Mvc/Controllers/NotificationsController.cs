using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Controllers;

[Authorize]
public class NotificationsController : Controller
{
    private readonly INotificationAppService _notifications;

    public NotificationsController(INotificationAppService notifications)
    {
        _notifications = notifications;
    }

    [HttpGet]
    public async Task<IActionResult> Summary()
    {
        var response = await _notifications.GetMyNotifications();

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
            return Json(new { count = 0, items = Array.Empty<object>() });

        return Json(new
        {
            count = response.Data.UnreadCount,
            items = response.Data.Items.Select(item => new
            {
                id = item.NotificationId,
                title = item.Title,
                body = item.Body,
                tone = item.Tone,
                read = item.IsRead,
                at = item.At.ToLocalTime().ToString("ddd d MMM, hh:mm tt"),
                url = item.Url
            })
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id)
    {
        var response = await _notifications.MarkAsRead(id);

        return Json(new
        {
            ok = response.Code == ResultStatusEnum.Success,
            message = response.Message
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        var response = await _notifications.MarkAllAsRead();

        return Json(new
        {
            ok = response.Code == ResultStatusEnum.Success,
            message = response.Message
        });
    }
}
