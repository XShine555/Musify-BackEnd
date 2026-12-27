using System.Net.Http.Headers;

namespace Musify.Api.Authentication
{
    /// <summary>Reads the profile of the user a token belongs to from the identity provider.</summary>
    public sealed class UserInfoClient(
        HttpClient httpClient,
        AuthenticationConfiguration authenticationConfiguration,
        ILogger<UserInfoClient> logger)
    {
        // The request that carries the token waits for this call, so a slow identity provider must not hold it for long.
        public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

        /// <summary>Returns null when the identity provider does not answer in time or answers with an error.</summary>
        public async Task<UserInfo?> GetAsync(string accessToken, string? tokenIssuer, CancellationToken cancellationToken)
        {
            using var request = CreateRequest(accessToken, tokenIssuer);

            try
            {
                using var response = await httpClient.SendAsync(request, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("The user info request returned {StatusCode}", (int)response.StatusCode);
                    return null;
                }

                return await response.Content.ReadFromJsonAsync<UserInfo>(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Failed to fetch the user info from the identity provider");
                return null;
            }
        }

        HttpRequestMessage CreateRequest(string accessToken, string? tokenIssuer)
        {
            var configuredIssuer = authenticationConfiguration.IssuerAddress.TrimEnd('/');
            var request = new HttpRequestMessage(HttpMethod.Get, $"{configuredIssuer}/oidc/v1/userinfo");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            // Zitadel only accepts a token for the address it was issued under. A token issued for another
            // accepted address (a device on the local network) names it here, since this call goes through the
            // configured internal address.
            if (!string.IsNullOrEmpty(tokenIssuer)
                && !string.Equals(tokenIssuer.TrimEnd('/'), configuredIssuer, StringComparison.OrdinalIgnoreCase)
                && Uri.TryCreate(tokenIssuer, UriKind.Absolute, out var issuerUri))
            {
                request.Headers.Add("x-zitadel-public-host", issuerUri.Authority);
            }

            return request;
        }
    }
}
