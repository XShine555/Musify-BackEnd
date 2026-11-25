using FluentValidation;
using Musify.Api.DataTransferObjects.CoAuthors;

namespace Musify.Api.Validators.CoAuthors
{
    public sealed class InviteCoAuthorRequestValidator : AbstractValidator<InviteCoAuthorRequest>
    {
        public InviteCoAuthorRequestValidator()
        {
            RuleFor(x => x.UserId).GreaterThan(0);
        }
    }
}
