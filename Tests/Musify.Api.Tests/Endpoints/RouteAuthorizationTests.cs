using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.Authentication;
using Musify.Api.Tests.TestSupport;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed partial class RouteAuthorizationTests(ApiTestFixture fixture)
    {
        // Every route a visitor can call without a session. Add one only when it must be public.
        static readonly string[] _publicRoutes =
        [
            "GET /albums",
            "GET /albums/{albumId}/tracks",
            "GET /albums/{id}",
            "GET /albums/{id}/cover",
            "GET /albums/users/{userId}",
            "GET /config/playback",
            "GET /genres",
            "GET /genres/available",
            "GET /playlists",
            "GET /playlists/featured",
            "GET /playlists/{id}",
            "GET /playlists/{id}/cover",
            "GET /playlists/{playlistId}/tracks",
            "GET /playlists/users/{userId}",
            "GET /tracks",
            "GET /tracks/{id}",
            "GET /tracks/{id}/cover",
            "GET /tracks/{id}/stream",
            "GET /tracks/users/{userId}",
            "GET /users",
            "GET /users/{id}",
            "GET /users/{id}/followers",
            "GET /users/{id}/following",
            "GET /users/{id}/profile",
        ];

        // Documentation pages, mapped only in the development environment.
        static readonly string[] _developmentPrefixes = ["/openapi", "/scalar"];

        sealed record Route(string Method, string Path, IReadOnlyList<IAuthorizeData> Authorization, bool AllowsAnonymous)
        {
            public bool IsPublic => Authorization.Count == 0 || AllowsAnonymous;

            public override string ToString() => $"{Method} {Path}";
        }

        [GeneratedRegex(@"\{[^}]+\}")]
        private static partial Regex RouteParameter();

        IReadOnlyList<Route> GetRoutes() =>
            fixture.Services.GetRequiredService<EndpointDataSource>().Endpoints
                .OfType<RouteEndpoint>()
                .SelectMany(endpoint => GetMethods(endpoint).Select(method => new Route(
                    method,
                    "/" + (endpoint.RoutePattern.RawText ?? string.Empty).Trim('/'),
                    endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(),
                    endpoint.Metadata.GetMetadata<IAllowAnonymous>() != null)))
                .Where(route => !_developmentPrefixes.Any(prefix => route.Path.StartsWith(prefix, StringComparison.Ordinal)))
                .ToList();

        static IReadOnlyList<string> GetMethods(RouteEndpoint endpoint)
        {
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods;

            return methods == null || methods.Count == 0 ? ["ANY"] : methods;
        }

        [Fact]
        public void PublicRoutes_AreOnlyTheListedOnes()
        {
            var publicRoutes = GetRoutes().Where(route => route.IsPublic).Select(route => route.ToString());

            Assert.Equal(_publicRoutes.Order(StringComparer.Ordinal), publicRoutes.Order(StringComparer.Ordinal));
        }

        [Fact]
        public void AdministrationRoutes_RequireTheAdministratorPolicy()
        {
            var routes = GetRoutes().Where(route => route.Path.StartsWith("/admin", StringComparison.Ordinal)).ToList();

            Assert.NotEmpty(routes);
            Assert.All(routes, route =>
                Assert.Contains(route.Authorization, data => data.Policy == AuthorizationPolicies.Administrator));
        }

        [Fact]
        public async Task ProtectedRoutes_RejectAnonymousRequests()
        {
            using var client = fixture.CreateAnonymousClient();
            var accepted = new List<string>();

            foreach (var route in GetRoutes().Where(route => !route.IsPublic))
            {
                var method = route.Method == "ANY" ? HttpMethod.Get : new HttpMethod(route.Method);
                using var request = new HttpRequestMessage(method, RouteParameter().Replace(route.Path, "1"));
                using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

                if (response.StatusCode != HttpStatusCode.Unauthorized)
                    accepted.Add($"{route}: {response.StatusCode}");
            }

            Assert.Empty(accepted);
        }
    }
}
