using FluentValidation;
using Musify.Api.DataTransferObjects.Administration;

namespace Musify.Api.Validators.Administration
{
    public sealed class AdminFeaturePlayListRequestValidator : AbstractValidator<AdminFeaturePlayListRequest>
    {
        public AdminFeaturePlayListRequestValidator()
        {
            RuleFor(x => x.Reason).AdminReason();
        }
    }
}
