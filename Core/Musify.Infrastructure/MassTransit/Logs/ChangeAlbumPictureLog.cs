namespace Musify.Infrastructure.MassTransit.Logs
{
    public record ChangeAlbumPictureLog(
        Guid AlbumId,
        string? PreviousOriginalPictureKey,
        string? PreviousSmallPictureKey,
        string? PreviousMediumPictureKey,
        string? PreviousLargePictureKey);
}
