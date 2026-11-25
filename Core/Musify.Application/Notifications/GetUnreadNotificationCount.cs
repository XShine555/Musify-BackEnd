using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Responses;

namespace Musify.Application.Notifications
{
    public union GetUnreadNotificationCountResult(UnreadNotificationCountApplicationResponse);

    public record GetUnreadNotificationCountQuery(long UserId)
        : IQuery<GetUnreadNotificationCountResult>;

    public class GetUnreadNotificationCountQueryHandler(IDatabase database)
        : IQueryHandler<GetUnreadNotificationCountQuery, GetUnreadNotificationCountResult>
    {
        public async ValueTask<GetUnreadNotificationCountResult> Handle(
            GetUnreadNotificationCountQuery request,
            CancellationToken cancellationToken)
        {
            var count = await database.Notifications
                .AsNoTracking()
                .CountAsync(
                    notification => notification.RecipientUserId == request.UserId && !notification.ReadAt.HasValue,
                    cancellationToken);

            return new UnreadNotificationCountApplicationResponse(count);
        }
    }
}
