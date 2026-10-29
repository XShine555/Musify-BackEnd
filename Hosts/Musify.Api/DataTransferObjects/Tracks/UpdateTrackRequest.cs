using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Tracks;

public record UpdateTrackRequest(
    string NewTitle,
    IReadOnlyCollection<Genre> NewTags,
    Guid? NewPictureIntentId);
