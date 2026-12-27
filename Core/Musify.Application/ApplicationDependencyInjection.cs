using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Musify.Application.Administration.Services;
using Musify.Application.Albums.Services;
using Musify.Application.Configuration;
using Musify.Application.Notifications.Services;
using Musify.Application.PlayBack.Services;
using Musify.Application.PlayLists.Services;
using Musify.Application.Services;
using Musify.Application.Tracks.Services;

namespace Musify.Application
{
    public static class ApplicationDependencyInjection
    {
        public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddMediator();
            services.TryAddSingleton(TimeProvider.System);
            services.AddScoped<AdminActivityRecorder>();
            services.AddScoped<NotificationPublisher>();
            services.AddScoped<TrackAccess>();
            services.AddScoped<PlayListAccess>();
            services.AddScoped<TrackCoAuthorRemover>();
            services.AddScoped<PlayListCoAuthorRemover>();
            services.AddScoped<UploadIntentValidator>();
            services.AddScoped<UploadIntentIssuer>();
            services.AddScoped<UploadProcessingStarter>();
            services.AddScoped<TrackPictureService>();
            services.AddScoped<PlayListPictureService>();
            services.AddScoped<AlbumPictureService>();
            services.AddSingleton<CoverLocator>();
            services.AddScoped<TrackStreamIssuer>();
            services.AddScoped<PlayBackCommandExecutor>();
            services.AddScoped<PlayBackSnapShotReader>();
            services.AddScoped<PlayBackContextTitleReader>();
            services.AddScoped<PlayBackAutoplaySelector>();
            services.AddScoped<PlayBackAutoplayRefiller>();
            services.AddScoped<PlayBackStateStore>();
            services.AddScoped<PlayBackContextResolver>();
            services.AddScoped<PlayBackDeviceStore>();
            services.AddScoped<PlayBackLeadership>();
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
            services.AddValidatedOptions<CoAuthorConfiguration>(configuration, CoAuthorConfiguration.SectionName);

            return services;
        }
    }
}
