using FluentValidation;
using Musify.Domain.Entities.Administration;

namespace Musify.Api.Validators.Administration
{
    public static class AdminRules
    {
        public const int MaximumTrackCount = 10000;

        public static IRuleBuilderOptions<T, string> AdminReason<T>(this IRuleBuilder<T, string> ruleBuilder) =>
            ruleBuilder
                .NotEmpty()
                .MaximumLength(AdminActivityFieldLimits.ReasonMaxLength);

        public static IRuleBuilderOptions<T, IReadOnlyList<Guid>> AdminTrackIds<T>(
            this IRuleBuilder<T, IReadOnlyList<Guid>> ruleBuilder) =>
            ruleBuilder
                .NotNull()
                .Must(trackIds => trackIds.Count <= MaximumTrackCount)
                .WithMessage($"At most {MaximumTrackCount} tracks are allowed.")
                .Must(trackIds => trackIds.All(trackId => trackId != Guid.Empty))
                .WithMessage("Track ids must not be empty.")
                .Must(trackIds => trackIds.Distinct().Count() == trackIds.Count)
                .WithMessage("The track list contains duplicated tracks.");
    }
}
