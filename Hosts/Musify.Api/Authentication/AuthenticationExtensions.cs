using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace Musify.Api.Authentication
{
    public static class AuthenticationExtensions
    {
        public static IServiceCollection AddAuthenticationConfiguration(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services
                .AddOptionsWithValidateOnStart<AuthenticationConfiguration>()
                .Bind(configuration.GetRequiredSection(AuthenticationConfiguration.SectionName))
                .ValidateDataAnnotations();

            services.AddSingleton(serviceProvider =>
                serviceProvider.GetRequiredService<IOptions<AuthenticationConfiguration>>().Value);

            services.AddMemoryCache();
            services.AddHttpClient();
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
