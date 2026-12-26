using FluentValidation;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.Validators.Uploads;

namespace Musify.Api.Validators.Tracks
{
    public sealed class RequestTrackUploadUrlsRequestValidator : AbstractValidator<RequestTrackUploadUrlsRequest>
    {
        public RequestTrackUploadUrlsRequestValidator()
        {
            RuleFor(x => x.PictureFileType)
                .PictureFileType();

            RuleFor(x => x.PictureContentType)
                .PictureContentType();

            RuleFor(x => x.AudioFileType)
                .AudioFileType();

            RuleFor(x => x.AudioContentType)
                .AudioContentType();

            RuleFor(x => x.ExpectedPictureSizeBytes)
                .GreaterThan(0)
                .When(x => x.ExpectedPictureSizeBytes.HasValue);

            RuleFor(x => x.ExpectedAudioSizeBytes)
                .GreaterThan(0)
                .When(x => x.ExpectedAudioSizeBytes.HasValue);
        }
    }
}
