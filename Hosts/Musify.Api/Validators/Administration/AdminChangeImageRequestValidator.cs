using FluentValidation;
using Musify.Api.DataTransferObjects.Administration;

namespace Musify.Api.Validators.Administration
{
    public sealed class AdminChangeImageRequestValidator : AbstractValidator<AdminChangeImageRequest>
    {
        public AdminChangeImageRequestValidator()
        {
            RuleFor(x => x.ImageIntentId).NotEmpty();

            RuleFor(x => x.Reason).AdminReason();
        }
    }
}
