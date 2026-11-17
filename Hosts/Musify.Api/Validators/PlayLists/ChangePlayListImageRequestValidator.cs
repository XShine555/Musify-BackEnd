using FluentValidation;
using Musify.Api.DataTransferObjects.PlayLists;

namespace Musify.Api.Validators.PlayLists
{
    public sealed class ChangePlayListImageRequestValidator : AbstractValidator<ChangePlayListImageRequest>
    {
        public ChangePlayListImageRequestValidator()
        {
            RuleFor(x => x.ImageIntentId)
                .NotEmpty();
        }
    }
}
