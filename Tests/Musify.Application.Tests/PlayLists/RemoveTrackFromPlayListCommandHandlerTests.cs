using Microsoft.EntityFrameworkCore;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class RemoveTrackFromPlayListCommandHandlerTests : HandlerTestBase
    {
        RemoveTrackFromPlayListCommandHandler CreateHandler() => new RemoveTrackFromPlayListCommandHandler(Database, new PlayListAccess(Database), NoOpLogger<RemoveTrackFromPlayListCommandHandler>());

        [Fact]
        public async Task Handle_TrackInPlayList_RemovesTheLink()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, playList, track, new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = track.Id, Position = 0 });

            var result = await CreateHandler().Handle(new RemoveTrackFromPlayListCommand(owner.Id, playList.Id, track.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Empty(Database.PlayListHasTracks);
        }

        [Fact]
        public async Task Handle_PlayListMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new RemoveTrackFromPlayListCommand(1, Guid.NewGuid(), Guid.NewGuid()), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndKeepsTheTrack()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var playList = TestEntities.PlayList(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner, stranger, playList, track,
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = track.Id, Position = 0 });

            var result = await CreateHandler().Handle(new RemoveTrackFromPlayListCommand(stranger.Id, playList.Id, track.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.Single(await StoredData.PlayListHasTracks.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_TrackNotLinked_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new RemoveTrackFromPlayListCommand(owner.Id, playList.Id, Guid.NewGuid()), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
