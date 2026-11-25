using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Administration;

namespace Musify.Application.Administration.Services
{
    public static class AdminReason
    {
        public const string Key = "Reason";

        public static ValidationFailed? Validate(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return new ValidationFailed([new ValidationIssue(Key, "A reason is required.")]);

            if (reason.Trim().Length > AdminActivityFieldLimits.ReasonMaxLength)
            {
                return new ValidationFailed([new ValidationIssue(
                    Key,
                    $"The reason must be at most {AdminActivityFieldLimits.ReasonMaxLength} characters.")]);
            }

            return null;
        }
    }
}
