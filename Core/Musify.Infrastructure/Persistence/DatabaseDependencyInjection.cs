using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Infrastructure.Configuration;

namespace Musify.Infrastructure.Persistence
{
    public static class DatabaseDependencyInjection
    {
        public static IServiceCollection AddDatabase(this IServiceCollection serviceDescriptors, IConfiguration configuration)
        {
            serviceDescriptors.AddValidatedOptions<DatabaseConfiguration>(configuration, DatabaseConfiguration.SectionName);

            serviceDescriptors.TryAddSingleton(TimeProvider.System);
            serviceDescriptors.AddSingleton<AuditableEntityInterceptor>();
            serviceDescriptors.AddDbContext<Database>();

            serviceDescriptors.AddScoped<IDatabase>(serviceProvider => serviceProvider.GetRequiredService<Database>());

            return serviceDescriptors;
        }
    }
}
