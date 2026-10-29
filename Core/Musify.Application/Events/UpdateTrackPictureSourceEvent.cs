using Musify.Application.Shared;

namespace Musify.Application.Events
{
    public record UpdateTrackPictureSourceEvent(
        Guid TrackId,
        Guid PictureIntentId,
        string Bucket,
        string PictureSourceKey,
        string PictureDestinationKey,
        ImageSize Small,
        ImageSize Medium,
        ImageSize Large);
}
