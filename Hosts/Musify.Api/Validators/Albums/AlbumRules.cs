using FluentValidation;

namespace Musify.Api.Validators.Albums
{
    public static class AlbumRules
    {
        public const int TitleMaxLength = 200;

        public const int DescriptionMaxLength = 256;

        public static IRuleBuilderOptions<T, string> AlbumTitle<T>(this IRuleBuilder<T, string> ruleBuilder) =>
            ruleBuilder
                .NotEmpty()
                .MaximumLength(TitleMaxLength);

        public static IRuleBuilderOptions<T, string?> AlbumDescription<T>(this IRuleBuilder<T, string?> ruleBuilder) =>
            ruleBuilder.MaximumLength(DescriptionMaxLength);

        public static IRuleBuilderOptions<T, int?> AlbumReleaseYearValue<T>(
            this IRuleBuilder<T, int?> ruleBuilder,
            TimeProvider timeProvider) =>
            ruleBuilder.InclusiveBetween(AlbumReleaseYear.Earliest, AlbumReleaseYear.GetLatest(timeProvider));
    }
}
