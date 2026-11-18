using Musify.Application.Shared;

namespace Musify.Application.Events
{
    public record ChangePlayListPictureEvent(
        Guid PlayListId,
        string Bucket,
        string SourceKey,
        ImageSize Small,
        ImageSize Medium,
        ImageSize Large);
}
