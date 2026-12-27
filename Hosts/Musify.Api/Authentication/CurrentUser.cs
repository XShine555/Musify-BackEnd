using System.Reflection;
using System.Security.Claims;

namespace Musify.Api.Authentication
{
    public sealed class CurrentUser : IBindableFromHttpContext<CurrentUser>
    {
        CurrentUser(ClaimsPrincipal principal)
        {
            var rawId = principal.FindFirstValue(OidcClaimTypes.Subject);
            if (long.TryParse(rawId, out var id) && id != 0)
                Id = id;
        }

        public long? Id { get; }

        public long RequiredId => Id ?? throw new InvalidOperationException("User Id claim is missing or invalid.");

        public static ValueTask<CurrentUser?> BindAsync(HttpContext context, ParameterInfo parameter) =>
            ValueTask.FromResult<CurrentUser?>(new CurrentUser(context.User));
    }
}
