using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Services;
using Musify.Application.PlayLists.Services;
using Musify.Tests.Shared;

namespace Musify.Application.Tests.TestSupport
{
    public static class PlayBackTestServices
    {
        public static PlayBackAutoplayRefiller CreateRefiller(IDatabase database, PlayBackConfiguration configuration) =>
            new PlayBackAutoplayRefiller(
                database,
                new PlayBackAutoplaySelector(database, TestClock.Create()),
                configuration);

        public static PlayBackSnapshotReader CreateSnapshotReader(IDatabase database) =>
            new PlayBackSnapshotReader(
                database,
                new PlayBackStateStore(database),
                new PlayBackContextTitleReader(database, new PlayListAccess(database)));

        public static PlayBackCommandExecutor CreateExecutor(
            IDatabase database,
            IEventBus eventBus,
            PlayBackConfiguration configuration) =>
            new PlayBackCommandExecutor(
                database,
                new PlayBackContextResolver(database, new PlayListAccess(database), configuration),
                new PlayBackQueue(configuration),
                eventBus,
                new PlayBackStateStore(database),
                new PlayBackDeviceStore(database, configuration, TestClock.Create()),
                CreateRefiller(database, configuration),
                TestClock.Create());
    }
}
