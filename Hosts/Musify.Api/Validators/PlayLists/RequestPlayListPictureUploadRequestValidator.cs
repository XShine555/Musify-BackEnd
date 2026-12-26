using FluentValidation;
using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.Validators.Uploads;

namespace Musify.Api.Validators.PlayLists
{
    public sealed class RequestPlayListPictureUploadRequestValidator : AbstractValidator<RequestPlayListPictureUploadRequest>
    {
        public RequestPlayListPictureUploadRequestValidator()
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
