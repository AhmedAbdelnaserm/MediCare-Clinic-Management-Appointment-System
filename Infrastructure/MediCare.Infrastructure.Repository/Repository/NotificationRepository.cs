using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository;
using MediCare.Infrastructure.Repository.Base;
using MediCare.Infrastructure.Repository.Context;
using System.Linq.Expressions;

namespace MediCare.Infrastructure.Repository.Repository;

public class NotificationRepository : BaseRepository<Notification>, INotificationRepository
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;

    public NotificationRepository(ApplicationDbContext appDbContext) : base(appDbContext)
    {
    }

    public override Expression<Func<Notification, object>> ColumnsMap(string sortingExpression)
    {
        return sortingExpression?.ToLower() switch
        {
            "isread" => x => x.IsRead,
            _ => x => x.CreationTime
        };
    }

    public async Task<List<Notification>> GetForUser(string userId, int take = 20)
    {
        var items = await GetWhereAsync(
            notification => notification.UserId == userId && notification.DeleteStatusId == NotDeleted);

        return items
            .OrderByDescending(notification => notification.CreationTime)
            .ThenByDescending(notification => notification.NotificationId)
            .Take(take <= 0 ? 20 : take)
            .ToList();
    }

    public Task<Notification?> GetForUser(int notificationId, string userId)
    {
        return FirstOrDefaultAsync(
            notification => notification.NotificationId == notificationId
                            && notification.UserId == userId
                            && notification.DeleteStatusId == NotDeleted);
    }

    public async Task<List<Notification>> GetUnreadForUser(string userId)
    {
        return await GetWhereAsync(
            notification => notification.UserId == userId
                            && !notification.IsRead
                            && notification.DeleteStatusId == NotDeleted);
    }

    public async Task<int> CountUnread(string userId)
    {
        return (await GetUnreadForUser(userId)).Count;
    }
}
