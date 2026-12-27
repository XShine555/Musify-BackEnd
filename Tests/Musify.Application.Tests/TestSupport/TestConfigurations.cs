using Musify.Application.Configuration;

namespace Musify.Application.Tests.TestSupport
{
    public static class TestConfigurations
    {
        public static ApplicationStorageConfiguration Storage(string bucket = "test-bucket") =>
            new() { Bucket = bucket };

        public static TrackConfiguration Track() => new TrackConfiguration();

        public static PlayListConfiguration PlayList() => new PlayListConfiguration();

        public static AlbumConfiguration Album() => new AlbumConfiguration();

        public static MixConfiguration Mix() => new MixConfiguration();

        public static CoAuthorConfiguration CoAuthor(int maximumPerResource = 10) =>
            new() { MaximumPerResource = maximumPerResource };

        public static UploadIntentConfiguration UploadIntent() => new UploadIntentConfiguration();

        public static StreamGatewayConfiguration StreamGateway(string publicBaseUrl = "https://stream.musify.test") =>
            new() { PublicBaseUrl = publicBaseUrl };

        public static PlayBackConfiguration PlayBack(bool allowAnonymousListening = false, int anonymousFragmentSeconds = 0, int maximumItems = 10_000, int devicePresenceSeconds = 45, int autoplayLowWaterMark = 10) =>
            new()
            {
                AllowAnonymousListening = allowAnonymousListening,
                AnonymousFragmentSeconds = anonymousFragmentSeconds,
                MaximumItems = maximumItems,
                DevicePresenceSeconds = devicePresenceSeconds,
                AutoplayLowWaterMark = autoplayLowWaterMark
            };
    }
}
