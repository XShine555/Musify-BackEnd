using System.Security.Claims;
using System.Text.Json;

namespace Musify.Api.Authentication
{
    public static class ZitadelRoleClaims
    {
        public const string ClaimType = "urn:zitadel:iam:org:project:roles";

        public static bool TryReadRoleNames(ClaimsPrincipal principal, out IReadOnlyList<string> roleNames)
        {
            var rolesClaim = principal.FindFirst(ClaimType);
            if (rolesClaim == null)
            {
                roleNames = [];
                return true;
            }

            try
            {
                using var document = JsonDocument.Parse(rolesClaim.Value);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    roleNames = [];
                    return false;
                }

                roleNames = document.RootElement.EnumerateObject().Select(property => property.Name).ToList();
                return true;
            }
            catch (JsonException)
            {
                roleNames = [];
                return false;
            }
        }
    }
}
