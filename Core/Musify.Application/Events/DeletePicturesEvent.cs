using Musify.Domain.ValueObjects;

namespace Musify.Application.Events
{
    /// <summary>
    /// Requests the deletion of the picture files a track, album or playlist no longer uses.
    /// </summary>
    /// <param name="Purpose">The kind of picture, which decides the folders of the files.</param>
    /// <param name="OwnerUserId">
    /// The owner of the resource, to find an original stored without its key. Null when the key is always known.
    /// </param>
    public record DeletePicturesEvent(
        UploadIntentPurpose Purpose,
        long? OwnerUserId,
        string? OriginalKey,
        string? OriginalName,
        string? SmallName,
        string? MediumName,
        string? LargeName);
}
