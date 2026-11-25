using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Domain.Entities.Notifications;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Notifications.Services
{
    public class NotificationPublisher(IDatabase database, TimeProvider timeProvider)
    {
        public void Publish(
            long recipientUserId,
            NotificationType type,
            long actorUserId,
            NotificationResourceKind resourceKind,
            Guid resourceId,
            string resourceName)
        {
            database.Notifications.Add(new Notification
            {
                RecipientUserId = recipientUserId,
                Type = type,
                ActorUserId = actorUserId,
                ResourceKind = resourceKind,
                ResourceId = resourceId,
                ResourceName = resourceName,
                CreatedAt = timeProvider.GetUtcNow().UtcDateTime
            });
        }

        public async Task WithdrawInvitationAsync(
            long recipientUserId,
            NotificationResourceKind resourceKind,
            Guid resourceId,
            CancellationToken cancellationToken)
        {
            var invitations = await database.Notifications
                .Where(notification => notification.RecipientUserId == recipientUserId
                    && notification.Type == NotificationType.CoAuthorInvitationReceived
                    && notification.ResourceKind == resourceKind
                    && notification.ResourceId == resourceId)
                .ToListAsync(cancellationToken);

            database.Notifications.RemoveRange(invitations);
        }
    }
}
