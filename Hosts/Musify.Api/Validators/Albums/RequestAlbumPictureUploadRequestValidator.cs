using FluentValidation;
using Musify.Api.DataTransferObjects.Albums;
using Musify.Api.Validators.Uploads;

namespace Musify.Api.Validators.Albums
{
    public sealed class RequestAlbumPictureUploadRequestValidator : AbstractValidator<RequestAlbumPictureUploadRequest>
    {
        public RequestAlbumPictureUploadRequestValidator()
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
