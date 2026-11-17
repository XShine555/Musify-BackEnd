using FluentValidation;
using Musify.Api.DataTransferObjects.PlayLists;

namespace Musify.Api.Validators.PlayLists
{
    public sealed class ChangePlayListRequestValidator : AbstractValidator<ChangePlayListRequest>
    {
        public ChangePlayListRequestValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .MaximumLength(50);

            RuleFor(x => x.Description)
                .MaximumLength(256);

            RuleFor(x => x.Visibility)
                .Must(visibility => Enum.IsDefined(visibility))
                .WithMessage("A valid visibility is required.");
        }
    }
}
