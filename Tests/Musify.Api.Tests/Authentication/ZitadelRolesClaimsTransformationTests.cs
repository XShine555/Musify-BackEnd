using System.Security.Claims;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Api.Authentication;
using Xunit;

namespace Musify.Api.Tests.Authentication
{
    public sealed class ZitadelRolesClaimsTransformationTests
    {
        const string AdministratorAndCuratorRoles =
            """{"administrator":{"1":"musify.example"},"curator":{"1":"musify.example"}}""";

        static readonly ZitadelRolesClaimsTransformation _transformation =
            new ZitadelRolesClaimsTransformation(NullLogger<ZitadelRolesClaimsTransformation>.Instance);

        static ClaimsPrincipal Principal(params Claim[] claims) =>
            new ClaimsPrincipal(new ClaimsIdentity(
                claims,
                authenticationType: "TestAuth",
                OidcClaimTypes.Name,
                OidcClaimTypes.Role));

        static IReadOnlyList<string> RoleNamesOf(ClaimsPrincipal principal) =>
            principal.FindAll(OidcClaimTypes.Role).Select(claim => claim.Value).ToList();

        [Fact]
        public async Task TransformAsync_ZitadelRolesClaim_AddsOneRoleClaimPerRoleName()
        {
            var principal = Principal(new Claim(ZitadelRoleClaims.ClaimType, AdministratorAndCuratorRoles));

            var transformed = await _transformation.TransformAsync(principal);

            Assert.Equal([RoleNames.Administrator, "curator"], RoleNamesOf(transformed));
            Assert.True(transformed.IsInRole(RoleNames.Administrator));
        }

        [Fact]
        public async Task TransformAsync_RunTwice_DoesNotDuplicateRoleClaims()
        {
            var principal = Principal(new Claim(ZitadelRoleClaims.ClaimType, AdministratorAndCuratorRoles));

            var once = await _transformation.TransformAsync(principal);
            var twice = await _transformation.TransformAsync(once);

            Assert.Equal([RoleNames.Administrator, "curator"], RoleNamesOf(twice));
        }

        [Fact]
        public async Task TransformAsync_DoesNotChangeTheOriginalPrincipal()
        {
            var principal = Principal(new Claim(ZitadelRoleClaims.ClaimType, AdministratorAndCuratorRoles));

            await _transformation.TransformAsync(principal);

            Assert.Empty(RoleNamesOf(principal));
        }

        [Fact]
        public async Task TransformAsync_WithoutRolesClaim_ReturnsThePrincipalUnchanged()
        {
            var principal = Principal(new Claim(OidcClaimTypes.Subject, "1"));

            var transformed = await _transformation.TransformAsync(principal);

            Assert.Same(principal, transformed);
            Assert.Empty(RoleNamesOf(transformed));
        }

        [Fact]
        public async Task TransformAsync_MalformedRolesClaim_AddsNoRoles()
        {
            var principal = Principal(new Claim(ZitadelRoleClaims.ClaimType, """["administrator"]"""));

            var transformed = await _transformation.TransformAsync(principal);

            Assert.Empty(RoleNamesOf(transformed));
        }
    }
}
