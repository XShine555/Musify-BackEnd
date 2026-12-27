using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Albums.Services;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Services;
using Musify.Application.Tracks.Services;
using Musify.Tests.Shared;

namespace Musify.Application.Tests.TestSupport
{
    public static class TestPictureServices
    {
        public static TrackPictureService CreateTrack(
            IDatabase database,
            IEventBus eventBus,
            IStorageService storageService) =>
            new TrackPictureService(
                CreateStarter(database, eventBus, storageService),
                TestConfigurations.Storage(),
                TestConfigurations.Track());

        public static PlayListPictureService CreatePlayList(
            IDatabase database,
            IEventBus eventBus,
            IStorageService storageService) =>
            new PlayListPictureService(
                CreateStarter(database, eventBus, storageService),
                TestConfigurations.Storage(),
                TestConfigurations.PlayList());

        public static AlbumPictureService CreateAlbum(
            IDatabase database,
            IEventBus eventBus,
            IStorageService storageService) =>
            new AlbumPictureService(
                CreateStarter(database, eventBus, storageService),
                TestConfigurations.Storage(),
                TestConfigurations.Album());

        public static UploadProcessingStarter CreateStarter(
            IDatabase database,
            IEventBus eventBus,
            IStorageService storageService) =>
            new UploadProcessingStarter(
                database,
                eventBus,
                new UploadIntentValidator(database, storageService, TestClock.Create()),
                TestConfigurations.UploadIntent(),
                NullLogger<UploadProcessingStarter>.Instance);
    }
}
