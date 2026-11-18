namespace Musify.Infrastructure.MassTransit.Arguments
{
    public record ChangeTrackPictureArguments(
        Guid TrackId,
        string OriginalPictureKey,
        string SmallPictureVariable,
        string MediumPictureVariable,
        string LargePictureVariable);
}
