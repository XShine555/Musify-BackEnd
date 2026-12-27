using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;

namespace Musify.Infrastructure.Jobs
{
    public static class JobsDependencyInjection
    {
        public static IServiceCollection AddJobs(this IServiceCollection serviceDescriptors, IConfiguration configuration)
        {
            serviceDescriptors.AddValidatedOptions<UploadIntentConfiguration>(configuration, UploadIntentConfiguration.SectionName);
            serviceDescriptors.AddValidatedOptions<StorageUsageConfiguration>(configuration, StorageUsageConfiguration.SectionName);

            serviceDescriptors.AddHostedService<UploadIntentExpirationJob>();
            serviceDescriptors.AddHostedService<TemporaryUploadsCleanupJob>();
            serviceDescriptors.AddHostedService<StorageUsageJob>();

            // The names identify the runs in the database. A new name runs the job again.
            serviceDescriptors.AddDailyJob<DailyMixGenerationJob>("daily-mix-generation", new TimeOnly(hour: 0, minute: 0));
            serviceDescriptors.AddDailyJob<ListeningHistoryCleanupJob>("listening-history-cleanup", new TimeOnly(hour: 3, minute: 0));
            serviceDescriptors.AddDailyJob<PlayBackReceiptCleanupJob>("playback-receipt-cleanup", new TimeOnly(hour: 4, minute: 0));
            serviceDescriptors.AddDailyJob<PlayBackDeviceCleanupJob>("playback-device-cleanup", new TimeOnly(hour: 4, minute: 15));

            return serviceDescriptors;
        }

        static void AddDailyJob<TJob>(this IServiceCollection serviceDescriptors, string name, TimeOnly runAt)
            where TJob : class, IDailyJob
        {
            serviceDescriptors.AddScoped<TJob>();
            serviceDescriptors.AddHostedService(serviceProvider => new DailyJobRunner<TJob>(
                name,
                runAt,
                serviceProvider.GetRequiredService<IServiceScopeFactory>(),
                serviceProvider.GetRequiredService<ILogger<TJob>>(),
                serviceProvider.GetRequiredService<TimeProvider>()));
        }
    }
}
