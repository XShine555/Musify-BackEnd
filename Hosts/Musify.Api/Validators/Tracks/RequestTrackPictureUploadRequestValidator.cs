using FluentValidation;
using Musify.Api.DataTransferObjects.Tracks;

namespace Musify.Api.Validators.Tracks
{
    public sealed class RequestTrackPictureUploadRequestValidator : AbstractValidator<RequestTrackPictureUploadRequest>
    {
        public RequestTrackPictureUploadRequestValidator()
        {
            RuleFor(x => x.FileType).NotEmpty();
            RuleFor(x => x.ContentType).NotEmpty();
            RuleFor(x => x.ExpectedSizeBytes)
                .GreaterThan(0)
                .When(x => x.ExpectedSizeBytes.HasValue);
        }
    }
}
