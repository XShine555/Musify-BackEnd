using FluentValidation;
using Musify.Api.DataTransferObjects.Tracks;

namespace Musify.Api.Validators.Tracks
{
    public sealed class ChangeTrackRequestValidator : AbstractValidator<ChangeTrackRequest>
    {
        public ChangeTrackRequestValidator()
        {
            RuleFor(x => x.Title).TrackTitle();

            RuleFor(x => x.Tags).Cascade(CascadeMode.Stop).TrackGenres();
        }
    }
}
