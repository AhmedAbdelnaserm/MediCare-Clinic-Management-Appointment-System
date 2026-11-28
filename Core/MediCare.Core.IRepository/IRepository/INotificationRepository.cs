using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository.Base;

namespace MediCare.Core.IRepository.IRepository;

public interface INotificationRepository : IBaseRepository<Notification>
{
    /// <summary>Newest notifications of one user. The user id always comes from the caller's session.</summary>
    Task<List<Notification>> GetForUser(string userId, int take = 20);

    /// <summary>One notification, only when it belongs to that user.</summary>
    Task<Notification?> GetForUser(int notificationId, string userId);

    Task<List<Notification>> GetUnreadForUser(string userId);

    Task<int> CountUnread(string userId);
}
