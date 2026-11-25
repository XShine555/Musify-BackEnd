using FluentValidation;
using Musify.Api.DataTransferObjects.Administration;
using Musify.Api.Validators.PlayLists;

namespace Musify.Api.Validators.Administration
{
    public sealed class AdminChangePlayListRequestValidator : AbstractValidator<AdminChangePlayListRequest>
    {
        public AdminChangePlayListRequestValidator()
        {
            RuleFor(x => x.OwnerUserId).GreaterThan(0);

            RuleFor(x => x.Name).PlayListName();

            RuleFor(x => x.Description).PlayListDescription();

            RuleFor(x => x.Visibility).PlayListVisibility();

            RuleFor(x => x.TrackIds).Cascade(CascadeMode.Stop).AdminTrackIds();

            RuleFor(x => x.Reason).AdminReason();
        }
    }
}
