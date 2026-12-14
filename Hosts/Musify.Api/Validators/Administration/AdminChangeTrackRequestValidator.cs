using FluentValidation;
using Musify.Api.DataTransferObjects.Administration;
using Musify.Api.Validators.Tracks;

namespace Musify.Api.Validators.Administration
{
    public sealed class AdminChangeTrackRequestValidator : AbstractValidator<AdminChangeTrackRequest>
    {
        public AdminChangeTrackRequestValidator()
        {
            RuleFor(x => x.OwnerUserId).GreaterThan(0);

            RuleFor(x => x.Title).TrackTitle();

            RuleFor(x => x.Tags).Cascade(CascadeMode.Stop).TrackGenres();

            RuleFor(x => x.Reason).AdminReason();
        }
    }
}
