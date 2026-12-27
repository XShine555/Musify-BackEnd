using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Musify.Api.Authentication;
using Xunit;

namespace Musify.Api.Tests.Authentication
{
    public sealed class CurrentUserTests
    {
        static async Task<CurrentUser> BindAsync(ClaimsPrincipal principal)
        {
            var context = new DefaultHttpContext { User = principal };
            var bound = await CurrentUser.BindAsync(context, parameter: null!);
            return bound!;
        }

        static ClaimsPrincipal AuthenticatedPrincipal(params Claim[] claims) =>
            new(new ClaimsIdentity(claims, authenticationType: "TestAuth"));

        [Fact]
        public async Task BindAsync_AuthenticatedPrincipal_ReadsTheIdFromTheSubject()
        {
            var user = await BindAsync(AuthenticatedPrincipal(new Claim(OidcClaimTypes.Subject, "42")));

            Assert.Equal(42, user.Id);
            Assert.Equal(42, user.RequiredId);
        }

        [Fact]
        public async Task BindAsync_AnonymousPrincipal_HasNoId()
        {
            var user = await BindAsync(new ClaimsPrincipal(new ClaimsIdentity()));

            Assert.Null(user.Id);
        }

        [Theory]
        [InlineData("not-a-number")]
        [InlineData("0")]
        [InlineData("")]
        public async Task BindAsync_NonNumericOrZeroSubject_LeavesIdNull(string rawId)
        {
            var user = await BindAsync(AuthenticatedPrincipal(new Claim(OidcClaimTypes.Subject, rawId)));

            Assert.Null(user.Id);
        }

        [Fact]
        public async Task RequiredId_MissingId_Throws()
        {
            var user = await BindAsync(new ClaimsPrincipal(new ClaimsIdentity()));

            Assert.Throws<InvalidOperationException>(() => user.RequiredId);
        }
    }
}
