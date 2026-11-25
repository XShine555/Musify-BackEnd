using FluentValidation;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Api.Validators.Tracks
{
    public static class TrackRules
    {
        public static IRuleBuilderOptions<T, string> TrackTitle<T>(this IRuleBuilder<T, string> ruleBuilder) =>
            ruleBuilder
                .NotEmpty()
                .MaximumLength(TrackChangeService.TitleMaxLength);

        public static IRuleBuilderOptions<T, IReadOnlyCollection<Genre>> TrackGenres<T>(
            this IRuleBuilder<T, IReadOnlyCollection<Genre>> ruleBuilder) =>
            ruleBuilder
                .NotEmpty()
                .WithMessage("At least one tag is required.")
                .Must(tags => tags.All(tag => Enum.IsDefined(tag)))
                .WithMessage("Valid genres are required.")
                .Must(tags => GenreCompatibility.FindConflicts(tags).Count == 0)
                .WithMessage((_, tags) =>
                {
                    var conflict = GenreCompatibility.FindConflicts(tags).First();
                    return $"Tags '{conflict.First}' and '{conflict.Second}' are not compatible.";
                });
    }
}
