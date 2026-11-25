using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Musify.Application.Administration.Services;
using Musify.Application.Configuration;
using Musify.Application.PlayBack.Services;
using Musify.Application.Services;

namespace Musify.Application
{
    public static class ApplicationDependencyInjection
    {
        public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddMediator();
            services.TryAddSingleton(TimeProvider.System);
            services.AddScoped<AdminActivityRecorder>();
            services.AddScoped<UploadIntentValidator>();
            services.AddScoped<TrackStreamIssuer>();
            services.AddScoped<PlayBackCommandExecutor>();
            services.AddScoped<PlayBackSnapShotReader>();
            services.AddScoped<PlayBackStateStore>();
            services.AddScoped<PlayBackContextResolver>();
            services.AddScoped<PlayBackDeviceStore>();
            services.AddSingleton<PlayBackQueue>();

            services.AddValidatedOptions<ApplicationStorageConfiguration>(configuration, ApplicationStorageConfiguration.SectionName);
            services.AddValidatedOptions<PlayListConfiguration>(configuration, PlayListConfiguration.SectionName);
            services.AddValidatedOptions<AlbumConfiguration>(configuration, AlbumConfiguration.SectionName);
            services.AddValidatedOptions<TrackConfiguration>(configuration, TrackConfiguration.SectionName);
            services.AddValidatedOptions<MixConfiguration>(configuration, MixConfiguration.SectionName);
            services.AddValidatedOptions<StreamGatewayConfiguration>(configuration, StreamGatewayConfiguration.SectionName);
            services.AddValidatedOptions<UploadIntentConfiguration>(configuration, UploadIntentConfiguration.SectionName);
            services.AddValidatedOptions<PlayBackConfiguration>(configuration, PlayBackConfiguration.SectionName);
            services.AddValidatedOptions<StorageUsageConfiguration>(configuration, StorageUsageConfiguration.SectionName);

            return services;
        }
    }
}
