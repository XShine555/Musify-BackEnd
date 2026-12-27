using Microsoft.Extensions.Configuration;
using Musify.Application.Configuration;
using Musify.Infrastructure.Configuration;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    /// <summary>A key in the settings of a host that no class reads stops its start, so the shipped files have none.</summary>
    public sealed class HostSettingsTests
    {
        static IConfiguration LoadSettings(string host)
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "BackEnd.slnx")))
                directory = directory.Parent;

            Assert.NotNull(directory);

            return new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(directory.FullName, "Hosts", host, "appsettings.json"))
                .Build();
        }

        static T Read<T>(IConfiguration settings, string sectionName)
        {
            var value = settings.GetRequiredSection(sectionName)
                .Get<T>(binder => binder.ErrorOnUnknownConfiguration = true);
            Assert.NotNull(value);

            return value;
        }

        [Theory]
        [InlineData("Musify.Api")]
        [InlineData("Musify.Worker")]
        public void SharedSections_HaveOnlyKnownKeysAndTheValuesInUse(string host)
        {
            var settings = LoadSettings(host);

            Read<TrackConfiguration>(settings, TrackConfiguration.SectionName);
            Read<AlbumConfiguration>(settings, AlbumConfiguration.SectionName);
            Read<PlayListConfiguration>(settings, PlayListConfiguration.SectionName);
            Read<MixConfiguration>(settings, MixConfiguration.SectionName);
            Read<StorageUsageConfiguration>(settings, StorageUsageConfiguration.SectionName);
            Read<ApplicationStorageConfiguration>(settings, ApplicationStorageConfiguration.SectionName);
            Read<MassTransitConfiguration>(settings, MassTransitConfiguration.SectionName);
            Read<DatabaseConfiguration>(settings, DatabaseConfiguration.SectionName);
            Read<InfrastructureStorageConfiguration>(settings, InfrastructureStorageConfiguration.SectionName);
            Read<OpenTelemetryConfiguration>(settings, OpenTelemetryConfiguration.SectionName);
            var uploads = Read<UploadIntentConfiguration>(settings, UploadIntentConfiguration.SectionName);

            var defaults = new UploadIntentConfiguration();
            Assert.Equal(defaults.TemporalRootPrefix, uploads.TemporalRootPrefix);
            Assert.Equal(defaults.TemporalUploadsRetentionDays, uploads.TemporalUploadsRetentionDays);
            Assert.Equal(defaults.TemporalCleanUpJobIntervalSeconds, uploads.TemporalCleanUpJobIntervalSeconds);
            Assert.Equal(defaults.MaxPictureUploadBytes, uploads.MaxPictureUploadBytes);
        }

        [Fact]
        public void ApiSections_HaveOnlyKnownKeys()
        {
            var settings = LoadSettings("Musify.Api");

            Read<StreamTicketConfiguration>(settings, StreamTicketConfiguration.SectionName);
        }

        [Fact]
        public void WorkerSections_HaveOnlyKnownKeys()
        {
            var settings = LoadSettings("Musify.Worker");

            Read<WorkerConfiguration>(settings, WorkerConfiguration.SectionName);
            Read<AudioConfiguration>(settings, AudioConfiguration.SectionName);
        }
    }
}
