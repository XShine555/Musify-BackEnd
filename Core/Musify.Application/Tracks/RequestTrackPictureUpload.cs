using Mediator;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union RequestTrackPictureUploadResult(TrackPictureUploadResponse, NotFound, Failure, ValidationFailed);

    public record RequestTrackPictureUploadCommand(
        long UserId,
        string FileType,
        string ContentType,
        long? ExpectedSizeBytes)
        : ICommand<RequestTrackPictureUploadResult>;

    public class RequestTrackPictureUploadCommandHandler(UploadIntentIssuer uploadIntentIssuer)
        : ICommandHandler<RequestTrackPictureUploadCommand, RequestTrackPictureUploadResult>
    {
        public async ValueTask<RequestTrackPictureUploadResult> Handle(
            RequestTrackPictureUploadCommand request,
            CancellationToken cancellationToken)
        {
            var picture = new UploadRequest(
                UploadIntentPurpose.TrackPicture,
                request.FileType,
                request.ContentType,
                request.ExpectedSizeBytes);
            var result = await uploadIntentIssuer.IssueAsync(request.UserId, [picture], cancellationToken);

            return result switch
            {
                IReadOnlyList<IssuedUpload> uploads => ToResponse(uploads.Single()),
                NotFound error => error,
                Failure error => error,
                ValidationFailed error => error,
            };
        }

        static TrackPictureUploadResponse ToResponse(IssuedUpload upload) => new TrackPictureUploadResponse(
            upload.IntentId,
            upload.Bucket,
            upload.Key,
            upload.ObjectName,
            upload.ContentType,
            upload.ExpiresInSeconds,
            upload.UploadUrl);
    }
}
