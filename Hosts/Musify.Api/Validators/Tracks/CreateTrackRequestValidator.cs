using FluentValidation;
using Musify.Api.DataTransferObjects.Tracks;

namespace Musify.Api.Validators.Tracks
{
    public sealed class CreateTrackRequestValidator : AbstractValidator<CreateTrackRequest>
    {
        public CreateTrackRequestValidator()
        {
            RuleFor(x => x.Title).TrackTitle();

            RuleFor(x => x.PictureIntentId)
                .NotEmpty();

            RuleFor(x => x.AudioIntentId)
                .NotEmpty();

            RuleFor(x => x.Tags).Cascade(CascadeMode.Stop).TrackGenres();
        }
    }
}
