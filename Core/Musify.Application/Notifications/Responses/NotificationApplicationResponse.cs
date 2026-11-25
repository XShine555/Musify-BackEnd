using Musify.Domain.Entities.Notifications;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Notifications.Responses
{
    public record NotificationApplicationResponse(
        Guid Id,
        NotificationType Type,
        long ActorUserId,
        string ActorName,
        NotificationResourceKind ResourceKind,
        Guid ResourceId,
        string ResourceName,
        DateTime CreatedAt,
        DateTime? ReadAt)
    {
        public static NotificationApplicationResponse FromEntity(Notification notification, string actorName) =>
            new NotificationApplicationResponse(
                notification.Id,
                notification.Type,
                notification.ActorUserId,
                actorName,
                notification.ResourceKind,
                notification.ResourceId,
                notification.ResourceName,
                notification.CreatedAt,
                notification.ReadAt);
    }
}
