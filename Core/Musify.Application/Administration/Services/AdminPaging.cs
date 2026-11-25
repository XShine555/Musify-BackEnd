using Musify.Application.Shared.Results;

namespace Musify.Application.Administration.Services
{
    public static class AdminPaging
    {
        public const int MaximumPageSize = 100;

        public static ValidationFailed? Validate(int pageNumber, int pageSize)
        {
            if (pageNumber < 1)
            {
                return new ValidationFailed([new ValidationIssue(
                    nameof(pageNumber),
                    "The page number must be at least 1.")]);
            }

            if (pageSize < 1 || pageSize > MaximumPageSize)
            {
                return new ValidationFailed([new ValidationIssue(
                    nameof(pageSize),
                    $"The page size must be between 1 and {MaximumPageSize}.")]);
            }

            return null;
        }
    }
}
