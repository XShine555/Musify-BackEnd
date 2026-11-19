namespace Musify.Application.Shared.Results
{
    public sealed record NotFound(string Description) : IAppError;

    public sealed record Forbidden(string Description) : IAppError;

    public sealed record Conflict(string Description) : IAppError;

    public sealed record Unauthorized(string Description) : IAppError;

    public sealed record Failure(string Description) : IAppError;
}
