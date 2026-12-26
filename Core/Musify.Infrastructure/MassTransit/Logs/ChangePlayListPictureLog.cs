namespace Musify.Infrastructure.MassTransit.Logs
{
    public record ChangePlayListPictureLog(
        Guid PlayListId,
        string? PreviousOriginalPictureKey,
        string? PreviousSmallPictureKey,
        string? PreviousMediumPictureKey,
        string? PreviousLargePictureKey);
}
