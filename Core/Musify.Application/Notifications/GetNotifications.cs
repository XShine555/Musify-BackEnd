using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Responses;
using Musify.Application.Shared;
using X.PagedList.EF;

namespace Musify.Application.Notifications
{
    public union GetNotificationsResult(PaginatedResponse<NotificationApplicationResponse>);

    public record GetNotificationsQuery(
        long UserId,
        bool UnreadOnly,
        int PageNumber,
        int PageSize)
        : IQuery<GetNotificationsResult>;

    public class GetNotificationsQueryHandler(IDatabase database)
        : IQueryHandler<GetNotificationsQuery, GetNotificationsResult>
    {
        public const int MaximumPageSize = 100;

        public async ValueTask<GetNotificationsResult> Handle(
            GetNotificationsQuery request,
            CancellationToken cancellationToken)
        {
            var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
            var pageSize = Math.Clamp(request.PageSize, 1, MaximumPageSize);

            var notificationsQuery = database.Notifications
                .AsNoTracking()
                .Where(notification => notification.RecipientUserId == request.UserId);

            if (request.UnreadOnly)
                notificationsQuery = notificationsQuery.Where(notification => !notification.ReadAt.HasValue);

            var totalCount = await notificationsQuery.CountAsync(cancellationToken);

            var pagedEntities = await notificationsQuery
                .OrderByDescending(notification => notification.CreatedAt)
                .ThenBy(notification => notification.Id)
                .Select(notification => new { Notification = notification, ActorName = notification.Actor.Name })
                .ToPagedListAsync(pageNumber, pageSize, totalCount, cancellationToken);

            return PaginatedResponse<NotificationApplicationResponse>.FromPagedList(
                pagedEntities,
                entry => NotificationApplicationResponse.FromEntity(entry.Notification, entry.ActorName));
        }
    }
}
