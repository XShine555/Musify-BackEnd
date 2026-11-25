using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Musify.Api.Authentication;
using Xunit;

namespace Musify.Api.Tests.Authentication
{
    public sealed class CurrentUserAdministratorTests
    {
        static async Task<CurrentUser> BindAsync(params Claim[] claims)
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "TestAuth"));
            var context = new DefaultHttpContext { User = principal };
            var bound = await CurrentUser.BindAsync(context, parameter: null!);
            return bound!;
        }

        [Fact]
        public async Task IsAdministrator_UserWithTheAdministratorRole_IsTrue()
        {
            var user = await BindAsync(
                new Claim(OidcClaimTypes.Subject, "1"),
                new Claim(OidcClaimTypes.Role, RoleNames.Administrator));

            Assert.True(user.IsAdministrator);
        }

        [Fact]
        public async Task IsAdministrator_UserWithAnotherRole_IsFalse()
        {
            var user = await BindAsync(
                new Claim(OidcClaimTypes.Subject, "1"),
                new Claim(OidcClaimTypes.Role, "curator"));

            Assert.False(user.IsAdministrator);
        }

        [Fact]
        public async Task IsAdministrator_UserWithoutRoles_IsFalse()
        {
            var user = await BindAsync(new Claim(OidcClaimTypes.Subject, "1"));

            Assert.False(user.IsAdministrator);
        }
    }
}
