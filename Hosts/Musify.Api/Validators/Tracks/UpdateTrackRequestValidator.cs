using FluentValidation;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Api.Validators.Tracks;

public sealed class UpdateTrackRequestValidator : AbstractValidator<UpdateTrackRequest>
{
    public UpdateTrackRequestValidator()
    {
        RuleFor(x => x.NewTitle)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.NewTags)
            .NotEmpty()
            .WithMessage("At least one tag is required.");

        RuleFor(x => x.NewTags)
            .Must(tags => GenreCompatibility.FindConflicts(tags).Count == 0)
            .When(x => x.NewTags is { Count: > 0 })
            .WithMessage(x =>
            {
                var conflict = GenreCompatibility.FindConflicts(x.NewTags).First();
                return $"Tags '{conflict.First}' and '{conflict.Second}' are not compatible.";
            } );
    }
}
