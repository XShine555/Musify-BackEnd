using Mediator;
using Musify.Application.Albums.Responses;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public union RequestAlbumPictureUploadResult(AlbumPictureUploadResponse, NotFound, Failure, ValidationFailed);

    public record RequestAlbumPictureUploadCommand(
        long UserId,
        string FileType,
        string ContentType,
        long? ExpectedSizeBytes)
        : ICommand<RequestAlbumPictureUploadResult>;

    public class RequestAlbumPictureUploadCommandHandler(UploadIntentIssuer uploadIntentIssuer)
        : ICommandHandler<RequestAlbumPictureUploadCommand, RequestAlbumPictureUploadResult>
    {
        public async ValueTask<RequestAlbumPictureUploadResult> Handle(
            RequestAlbumPictureUploadCommand request,
            CancellationToken cancellationToken)
        {
            var picture = new UploadRequest(
                UploadIntentPurpose.AlbumPicture,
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

        static AlbumPictureUploadResponse ToResponse(IssuedUpload upload) => new AlbumPictureUploadResponse(
            upload.IntentId,
            upload.Bucket,
            upload.Key,
            upload.ObjectName,
            upload.ContentType,
            upload.ExpiresInSeconds,
            upload.UploadUrl);
    }
}
