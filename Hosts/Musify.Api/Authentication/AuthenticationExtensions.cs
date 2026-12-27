using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Musify.Application.Configuration;

namespace Musify.Api.Authentication
{
    public static class AuthenticationExtensions
    {
        public static IServiceCollection AddAuthenticationConfiguration(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddValidatedOptions<AuthenticationConfiguration>(configuration, AuthenticationConfiguration.SectionName);

            services.AddMemoryCache();
            services.AddHttpClient<UserInfoClient>(client => client.Timeout = UserInfoClient.RequestTimeout);
            services.AddScoped<JwtBearerEventsHandler>();
            services.AddTransient<IClaimsTransformation, ZitadelRolesClaimsTransformation>();
            services.ConfigureOptions<JwtBearerOptionsSetup>();

            services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer();

            services
                .AddAuthorizationBuilder()
                .AddPolicy(
                    AuthorizationPolicies.Administrator,
                    policy => policy.RequireClaim(OidcClaimTypes.Role, RoleNames.Administrator));

            return services;
        }
    }
}
