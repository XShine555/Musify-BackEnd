namespace Musify.Application.Shared.Results
{
    public sealed record ValidationIssue(string Key, string Description);

    public sealed record ValidationFailed(IReadOnlyList<ValidationIssue> Issues) : IAppError
    {
        // Key used for validation failures that do not name a specific field; keeps the API response shape stable.
        public const string DefaultKey = "General.Validation";

        public ValidationFailed(string description)
            : this([new ValidationIssue(DefaultKey, description)])
        {
        }

        public string Description => string.Join("; ", Issues.Select(issue => issue.Description));
    }
}
