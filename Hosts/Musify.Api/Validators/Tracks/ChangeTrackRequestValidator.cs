using FluentValidation;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Api.Validators.Tracks
{
    public sealed class ChangeTrackRequestValidator : AbstractValidator<ChangeTrackRequest>
    {
        public ChangeTrackRequestValidator()
        {
            RuleFor(x => x.Title)
                .NotEmpty()
                .MaximumLength(200);

            RuleFor(x => x.Tags)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .WithMessage("At least one tag is required.")
                .Must(tags => tags.All(tag => Enum.IsDefined(tag)))
                .WithMessage("Valid genres are required.")
                .Must(tags => GenreCompatibility.FindConflicts(tags).Count == 0)
                .WithMessage(x =>
                {
                    var conflict = GenreCompatibility.FindConflicts(x.Tags).First();
                    return $"Tags '{conflict.First}' and '{conflict.Second}' are not compatible.";
                });
        }
    }
}
