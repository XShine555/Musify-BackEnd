namespace Musify.Infrastructure.MassTransit.Arguments
{
    public record ChangePlayListPictureArguments(
        Guid PlayListId,
        string OriginalPictureKey,
        string SmallPictureVariable,
        string MediumPictureVariable,
        string LargePictureVariable);
}
