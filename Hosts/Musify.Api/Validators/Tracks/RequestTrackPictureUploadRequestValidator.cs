using FluentValidation;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.Validators.Uploads;

namespace Musify.Api.Validators.Tracks
{
    public sealed class RequestTrackPictureUploadRequestValidator : AbstractValidator<RequestTrackPictureUploadRequest>
    {
        public RequestTrackPictureUploadRequestValidator()
        {
            RuleFor(x => x.FileType)
                .PictureFileType();

            RuleFor(x => x.ContentType)
                .PictureContentType();

            RuleFor(x => x.ExpectedSizeBytes)
                .GreaterThan(0)
                .When(x => x.ExpectedSizeBytes.HasValue);
        }
    }
}
