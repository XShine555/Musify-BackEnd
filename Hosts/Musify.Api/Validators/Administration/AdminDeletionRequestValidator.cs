using FluentValidation;
using Musify.Api.DataTransferObjects.Administration;

namespace Musify.Api.Validators.Administration
{
    public sealed class AdminDeletionRequestValidator : AbstractValidator<AdminDeletionRequest>
    {
        public AdminDeletionRequestValidator()
        {
            RuleFor(x => x.Reason).AdminReason();
        }
    }
}
