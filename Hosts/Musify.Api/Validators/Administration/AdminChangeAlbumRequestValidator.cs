using FluentValidation;
using Musify.Api.DataTransferObjects.Administration;
using Musify.Api.Validators.Albums;

namespace Musify.Api.Validators.Administration
{
    public sealed class AdminChangeAlbumRequestValidator : AbstractValidator<AdminChangeAlbumRequest>
    {
        public AdminChangeAlbumRequestValidator(TimeProvider timeProvider)
        {
            RuleFor(x => x.OwnerUserId).GreaterThan(0);

            RuleFor(x => x.Title).AlbumTitle();

            RuleFor(x => x.Description).AlbumDescription();

            RuleFor(x => x.ReleaseYear).AlbumReleaseYearValue(timeProvider);

            RuleFor(x => x.TrackIds).Cascade(CascadeMode.Stop).AdminTrackIds();

            RuleFor(x => x.Reason).AdminReason();
        }
    }
}
