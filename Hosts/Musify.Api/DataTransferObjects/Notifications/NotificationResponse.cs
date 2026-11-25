using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Notifications
{
    public sealed record NotificationResponse(
        Guid Id,
        NotificationType Type,
        string ActorUserId,
        string ActorName,
        NotificationResourceKind ResourceKind,
        Guid ResourceId,
        string ResourceName,
        DateTime CreatedAt,
        DateTime? ReadAt);
}
