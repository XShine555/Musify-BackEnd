using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;

namespace Musify.Api.Authentication
{
    public sealed class ZitadelRolesClaimsTransformation(ILogger<ZitadelRolesClaimsTransformation> logger)
        : IClaimsTransformation
    {
        public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
        {
            if (!ZitadelRoleClaims.TryReadRoleNames(principal, out var roleNames))
            {
                logger.LogWarning(
                    "The {ClaimType} claim is not a JSON object; no roles were mapped",
                    ZitadelRoleClaims.ClaimType);
                return Task.FromResult(principal);
            }

            var missingRoleNames = roleNames
                .Where(roleName => !principal.HasClaim(OidcClaimTypes.Role, roleName))
                .ToList();
            if (missingRoleNames.Count == 0)
                return Task.FromResult(principal);

            var transformed = new ClaimsPrincipal(principal.Identities.Select(item => item.Clone()));
            var identity = transformed.Identities.First(item =>
                item.HasClaim(claim => claim.Type == ZitadelRoleClaims.ClaimType));
            foreach (var roleName in missingRoleNames)
            {
                identity.AddClaim(new Claim(OidcClaimTypes.Role, roleName));
            }

            return Task.FromResult(transformed);
        }
    }
}
