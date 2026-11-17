namespace Musify.Api.DataTransferObjects.Tracks
{
    public record RequestTrackPictureUploadRequest(
        string FileType,
        string ContentType,
        long? ExpectedSizeBytes);
}
