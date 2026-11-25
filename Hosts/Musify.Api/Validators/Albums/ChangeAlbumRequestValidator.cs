using FluentValidation;
using Musify.Api.DataTransferObjects.Albums;

namespace Musify.Api.Validators.Albums
{
    public sealed class ChangeAlbumRequestValidator : AbstractValidator<ChangeAlbumRequest>
    {
        public ChangeAlbumRequestValidator(TimeProvider timeProvider)
        {
            RuleFor(x => x.Title).AlbumTitle();

            RuleFor(x => x.Description).AlbumDescription();

            RuleFor(x => x.ReleaseYear).AlbumReleaseYearValue(timeProvider);
        }
    }
}
