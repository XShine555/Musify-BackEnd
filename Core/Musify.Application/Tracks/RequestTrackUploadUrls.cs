using Mediator;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union RequestTrackUploadUrlsResult(TrackUploadUrlsResponse, NotFound, Failure, ValidationFailed);

    public record RequestTrackUploadUrlsCommand(
        long UserId,
        string PictureFileType,
        string PictureContentType,
        string AudioFileType,
        string AudioContentType,
        long? ExpectedPictureSizeBytes,
        long? ExpectedAudioSizeBytes)
        : ICommand<RequestTrackUploadUrlsResult>;

    public class RequestTrackUploadUrlsCommandHandler(UploadIntentIssuer uploadIntentIssuer)
        : ICommandHandler<RequestTrackUploadUrlsCommand, RequestTrackUploadUrlsResult>
    {
        public async ValueTask<RequestTrackUploadUrlsResult> Handle(
            RequestTrackUploadUrlsCommand request,
            CancellationToken cancellationToken)
        {
            var picture = new UploadRequest(
                UploadIntentPurpose.TrackPicture,
                request.PictureFileType,
                request.PictureContentType,
                request.ExpectedPictureSizeBytes);
            var audio = new UploadRequest(
                UploadIntentPurpose.TrackAudio,
                request.AudioFileType,
                request.AudioContentType,
                request.ExpectedAudioSizeBytes);
            var result = await uploadIntentIssuer.IssueAsync(request.UserId, [picture, audio], cancellationToken);

            return result switch
            {
                IReadOnlyList<IssuedUpload> uploads => ToResponse(picture: uploads[0], audio: uploads[1]),
                NotFound error => error,
                Failure error => error,
                ValidationFailed error => error,
            };
        }

        static TrackUploadUrlsResponse ToResponse(IssuedUpload picture, IssuedUpload audio) => new TrackUploadUrlsResponse(
            picture.IntentId,
            audio.IntentId,
            picture.Bucket,
            picture.Key,
            picture.ObjectName,
            picture.ContentType,
            picture.UploadUrl,
            audio.Key,
            audio.ObjectName,
            audio.ContentType,
            audio.UploadUrl,
            picture.ExpiresInSeconds);
    }
}
