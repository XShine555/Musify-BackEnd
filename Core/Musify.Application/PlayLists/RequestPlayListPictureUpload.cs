using Mediator;
using Musify.Application.PlayLists.Responses;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union RequestPlayListPictureUploadResult(PlayListPictureUploadResponse, NotFound, Failure, ValidationFailed);

    public record RequestPlayListPictureUploadCommand(
        long UserId,
        string FileType,
        string ContentType,
        long? ExpectedSizeBytes)
        : ICommand<RequestPlayListPictureUploadResult>;

    public class RequestPlayListPictureUploadCommandHandler(UploadIntentIssuer uploadIntentIssuer)
        : ICommandHandler<RequestPlayListPictureUploadCommand, RequestPlayListPictureUploadResult>
    {
        public async ValueTask<RequestPlayListPictureUploadResult> Handle(
            RequestPlayListPictureUploadCommand request,
            CancellationToken cancellationToken)
        {
            var picture = new UploadRequest(
                UploadIntentPurpose.PlayListPicture,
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

        static PlayListPictureUploadResponse ToResponse(IssuedUpload upload) => new PlayListPictureUploadResponse(
            upload.IntentId,
            upload.Bucket,
            upload.Key,
            upload.ObjectName,
            upload.ContentType,
            upload.ExpiresInSeconds,
            upload.UploadUrl);
    }
}
