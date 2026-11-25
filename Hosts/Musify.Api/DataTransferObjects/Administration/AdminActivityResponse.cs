using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminActivityResponse(
        Guid Id,
        string ActorUserId,
        string ActorName,
        AdminResourceKind ResourceKind,
        Guid ResourceId,
        string ResourceName,
        AdminChange Change,
        string Reason,
        DateTime OccurredAt);
}
