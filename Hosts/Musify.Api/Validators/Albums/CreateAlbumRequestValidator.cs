using FluentValidation;
using Musify.Api.DataTransferObjects.Albums;

namespace Musify.Api.Validators.Albums
{
    public sealed class CreateAlbumRequestValidator : AbstractValidator<CreateAlbumRequest>
    {
        public CreateAlbumRequestValidator(TimeProvider timeProvider)
        {
            RuleFor(x => x.Title).AlbumTitle();

            RuleFor(x => x.Description).AlbumDescription();

            RuleFor(x => x.ReleaseYear).AlbumReleaseYearValue(timeProvider);

            RuleFor(x => x.PictureIntentId)
                .NotEmpty();
        }
    }
}
