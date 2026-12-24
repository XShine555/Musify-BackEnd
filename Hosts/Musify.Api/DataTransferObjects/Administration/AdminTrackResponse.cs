using Musify.Api.DataTransferObjects.CoAuthors;
using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminTrackResponse(
        Guid Id,
        string Title,
        string OwnerUserId,
        string OwnerName,
        IReadOnlyCollection<Genre> Tags,
        bool IsExplicit,
        double Duration,
        ProcessingStatus AudioStatus,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        IReadOnlyList<CoAuthorResponse> CoAuthors);
}
