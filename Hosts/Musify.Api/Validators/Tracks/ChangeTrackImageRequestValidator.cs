using FluentValidation;
using Musify.Api.DataTransferObjects.Tracks;

namespace Musify.Api.Validators.Tracks
{
    public sealed class ChangeTrackImageRequestValidator : AbstractValidator<ChangeTrackImageRequest>
    {
        public ChangeTrackImageRequestValidator()
        {
            RuleFor(x => x.ImageIntentId)
                .NotEmpty();
        }
    }
}
