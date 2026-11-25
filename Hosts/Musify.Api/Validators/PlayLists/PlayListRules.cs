using FluentValidation;
using Musify.Domain.ValueObjects;

namespace Musify.Api.Validators.PlayLists
{
    public static class PlayListRules
    {
        public const int NameMaxLength = 50;

        public const int DescriptionMaxLength = 256;

        public static IRuleBuilderOptions<T, string> PlayListName<T>(this IRuleBuilder<T, string> ruleBuilder) =>
            ruleBuilder
                .NotEmpty()
                .MaximumLength(NameMaxLength);

        public static IRuleBuilderOptions<T, string?> PlayListDescription<T>(
            this IRuleBuilder<T, string?> ruleBuilder) =>
            ruleBuilder.MaximumLength(DescriptionMaxLength);

        public static IRuleBuilderOptions<T, PlaylistVisibility> PlayListVisibility<T>(
            this IRuleBuilder<T, PlaylistVisibility> ruleBuilder) =>
            ruleBuilder
                .Must(visibility => Enum.IsDefined(visibility))
                .WithMessage("A valid visibility is required.");
    }
}
