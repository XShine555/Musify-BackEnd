namespace Musify.Infrastructure.MassTransit.Arguments
{
    public record ChangeAlbumPictureArguments(
        Guid AlbumId,
        string OriginalPictureKey,
        string SmallPictureVariable,
        string MediumPictureVariable,
        string LargePictureVariable);
}
