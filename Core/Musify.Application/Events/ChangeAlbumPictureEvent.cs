using Musify.Application.Shared;

namespace Musify.Application.Events
{
    public record ChangeAlbumPictureEvent(
        Guid AlbumId,
        string Bucket,
        string SourceKey,
        ImageSize Small,
        ImageSize Medium,
        ImageSize Large);
}
