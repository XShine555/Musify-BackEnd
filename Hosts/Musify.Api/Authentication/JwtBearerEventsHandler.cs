using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.JsonWebTokens;
using Musify.Application.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Api.Authentication
{
    public sealed class JwtBearerEventsHandler(
        IMediator mediator,
        IMemoryCache cache,
        UserInfoClient userInfoClient,
        ILogger<JwtBearerEventsHandler> logger) : JwtBearerEvents
    {
        static readonly TimeSpan _userSyncCacheTtl = TimeSpan.FromMinutes(15);

        // Short, so the profile is read again soon after the identity provider recovers.
        static readonly TimeSpan _incompleteUserSyncCacheTtl = TimeSpan.FromSeconds(30);

        public override Task MessageReceived(MessageReceivedContext context)
        {
            // SignalR transports the bearer token in the query string for WebSocket/SSE
            // connections. Restrict query-string token handling to the playback hub.
            if (context.Request.Path.StartsWithSegments("/playback/hub")
                && context.Request.Query.TryGetValue("access_token", out var accessToken))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        }

        public override async Task TokenValidated(TokenValidatedContext tokenValidatedContext)
        {
            var principal = tokenValidatedContext.Principal;
            if (principal == null)
                throw new InvalidOperationException("The validated token has no principal.");

            var subject = principal.FindFirstValue(OidcClaimTypes.Subject);
            if (subject == null || !long.TryParse(subject, out var userId))
            {
                logger.LogWarning("Token subject '{Subject}' is not a numeric id; skipping user provisioning", subject);
                return;
            }

            var isAdministrator = ZitadelRoleClaims.TryReadRoleNames(principal, out var roleNames)
                && roleNames.Contains(RoleNames.Administrator);
            var role = isAdministrator ? UserRole.Administrator : UserRole.Listener;

            var cacheKey = $"user-synced:{userId}:{role}";
            if (cache.TryGetValue(cacheKey, out _))
                return;

            var userInfo = await FetchUserInfoAsync(
                tokenValidatedContext,
                principal.FindFirstValue(JwtRegisteredClaimNames.Iss));

            var username = userInfo?.Name
                ?? userInfo?.PreferredUsername
                ?? userInfo?.Email
                ?? principal.FindFirstValue(OidcClaimTypes.Name)
                ?? principal.FindFirstValue(OidcClaimTypes.PreferredUsername)
                ?? principal.FindFirstValue(OidcClaimTypes.Email)
                ?? subject;
            var firstName = userInfo?.GivenName ?? principal.FindFirstValue(OidcClaimTypes.GivenName);
            var secondName = userInfo?.FamilyName ?? principal.FindFirstValue(OidcClaimTypes.FamilyName);
            var profilePictureUrl = userInfo?.Picture ?? principal.FindFirstValue(OidcClaimTypes.Picture);

            try
            {
                await mediator.Send(
                    new SyncUserCommand(userId, username, firstName, secondName, profilePictureUrl, role, HasIdentityProfile: userInfo != null),
                    tokenValidatedContext.HttpContext.RequestAborted);

                cache.Set(cacheKey, value: true, userInfo != null ? _userSyncCacheTtl : _incompleteUserSyncCacheTtl);
            }
            catch (Exception exception) when (!tokenValidatedContext.HttpContext.RequestAborted.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to sync user {UserId} during token validation", userId);
            }
        }

        async Task<UserInfo?> FetchUserInfoAsync(TokenValidatedContext tokenValidatedContext, string? tokenIssuer)
        {
            var authorizationHeader = tokenValidatedContext.HttpContext.Request.Headers.Authorization.ToString();
            if (!authorizationHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                return null;

            var accessToken = authorizationHeader["Bearer ".Length..].Trim();
            if (accessToken.Length == 0)
                return null;

            return await userInfoClient.GetAsync(
                accessToken,
                tokenIssuer,
                tokenValidatedContext.HttpContext.RequestAborted);
        }

        public override Task AuthenticationFailed(AuthenticationFailedContext context)
        {
            // A client that leaves cancels the validation: the token is not at fault.
            if (!context.HttpContext.RequestAborted.IsCancellationRequested)
                logger.LogWarning(context.Exception, "JWT authentication failed");

            return Task.CompletedTask;
        }

        public override Task Challenge(JwtBearerChallengeContext context)
        {
            if (context.AuthenticateFailure != null)
            {
                logger.LogWarning("JWT challenge: {Error} - {Description}", context.Error, context.ErrorDescription);
            }

            return Task.CompletedTask;
        }
    }
}
