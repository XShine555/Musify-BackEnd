using FluentValidation;
using Musify.Api.DataTransferObjects.PlayLists;

namespace Musify.Api.Validators.PlayLists
{
    public sealed class CreatePlayListRequestValidator : AbstractValidator<CreatePlayListRequest>
    {
        public CreatePlayListRequestValidator()
        {
            RuleFor(x => x.Name).PlayListName();

            RuleFor(x => x.Description).PlayListDescription();

            RuleFor(x => x.Visibility).PlayListVisibility();
        }
    }
}
