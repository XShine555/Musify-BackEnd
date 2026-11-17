using FluentValidation;
using Musify.Api.DataTransferObjects.Albums;

namespace Musify.Api.Validators.Albums
{
    public sealed class ChangeAlbumImageRequestValidator : AbstractValidator<ChangeAlbumImageRequest>
    {
        public ChangeAlbumImageRequestValidator()
        {
            RuleFor(x => x.ImageIntentId)
                .NotEmpty();
        }
    }
}
