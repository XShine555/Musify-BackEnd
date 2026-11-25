using System.Security.Claims;
using Musify.Api.Authentication;
using Xunit;

namespace Musify.Api.Tests.Authentication
{
    public sealed class ZitadelRoleClaimsTests
    {
        static ClaimsPrincipal Principal(params Claim[] claims) =>
            new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "TestAuth"));

        [Fact]
        public void TryReadRoleNames_ObjectClaim_ReturnsItsKeys()
        {
            var principal = Principal(new Claim(
                ZitadelRoleClaims.ClaimType,
                """{"administrator":{"260000000000000001":"musify.example"},"curator":{"260000000000000001":"musify.example"}}"""));

            var read = ZitadelRoleClaims.TryReadRoleNames(principal, out var roleNames);

            Assert.True(read);
            Assert.Equal([RoleNames.Administrator, "curator"], roleNames);
        }

        [Fact]
        public void TryReadRoleNames_MissingClaim_ReturnsNoRoles()
        {
            var read = ZitadelRoleClaims.TryReadRoleNames(Principal(), out var roleNames);

            Assert.True(read);
            Assert.Empty(roleNames);
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("[\"administrator\"]")]
        [InlineData("\"administrator\"")]
        public void TryReadRoleNames_MalformedClaim_ReportsFailureWithoutRoles(string value)
        {
            var read = ZitadelRoleClaims.TryReadRoleNames(Principal(new Claim(ZitadelRoleClaims.ClaimType, value)), out var roleNames);

            Assert.False(read);
            Assert.Empty(roleNames);
        }
    }
}
