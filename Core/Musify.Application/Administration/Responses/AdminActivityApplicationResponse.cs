using Musify.Domain.Entities.Administration;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration.Responses
{
    public record AdminActivityApplicationResponse(
        Guid Id,
        long ActorUserId,
        string ActorName,
        AdminResourceKind ResourceKind,
        Guid ResourceId,
        string ResourceName,
        AdminChange Change,
        string Reason,
        DateTime OccurredAt)
    {
        public static AdminActivityApplicationResponse FromEntity(AdminActivity activity) =>
            new AdminActivityApplicationResponse(
                activity.Id,
                activity.ActorUserId,
                activity.Actor.Name,
                activity.ResourceKind,
                activity.ResourceId,
                activity.ResourceName,
                activity.Change,
                activity.Reason,
                activity.OccurredAt);
    }
}
