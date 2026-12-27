using Microsoft.EntityFrameworkCore;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class AddTrackToPlayListCommandHandlerTests : HandlerTestBase
    {
        AddTrackToPlayListCommandHandler CreateHandler() => new AddTrackToPlayListCommandHandler(Database, new PlayListAccess(Database), NoOpLogger<AddTrackToPlayListCommandHandler>(), TestClock.Create());

        [Fact]
        public async Task Handle_FirstTrack_AddsItAtPositionZero()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, playList, track);

            var result = await CreateHandler().Handle(new AddTrackToPlayListCommand(owner.Id, playList.Id, track.Id), TestContext.Current.CancellationToken);

            var added = result.AssertSuccess<TrackApplicationResponse>();
            Assert.Equal(track.Id, added.Id);
            Assert.Equal(ResourceRole.Owner, added.Role);
            var link = Assert.Single(await Database.PlayListHasTracks.ToListAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, link.Position);
        }

        [Fact]
        public async Task Handle_PlayListAlreadyHasTracks_AppendsAtNextPosition()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var existingTrack = TestEntities.Track(owner, "Existing");
            var newTrack = TestEntities.Track(owner, "New");
            await SeedAsync(
                owner, playList, existingTrack, newTrack,
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = existingTrack.Id, Position = 0 });

            var result = await CreateHandler().Handle(new AddTrackToPlayListCommand(owner.Id, playList.Id, newTrack.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var newLink = await Database.PlayListHasTracks.SingleAsync(link => link.TrackId == newTrack.Id, TestContext.Current.CancellationToken);
            Assert.Equal(1, newLink.Position);
        }

        [Fact]
        public async Task Handle_TrackRemovedWhileItIsAdded_StillReturnsTheAddedTrack()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, playList, track);

            OnNextSave(() => StoredData.Tracks.ExecuteUpdate(
                updates => updates.SetProperty(item => item.LifeCycleStatus, LifeCycleStatus.Removing)));

            var result = await CreateHandler().Handle(new AddTrackToPlayListCommand(owner.Id, playList.Id, track.Id), TestContext.Current.CancellationToken);

            Assert.Equal(track.Id, result.AssertSuccess<TrackApplicationResponse>().Id);
            Assert.Equal(1, await StoredData.PlayListHasTracks.CountAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_PlayListMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new AddTrackToPlayListCommand(1, Guid.NewGuid(), Guid.NewGuid()), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndAddsNothing()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var playList = TestEntities.PlayList(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, stranger, playList, track);

            var result = await CreateHandler().Handle(new AddTrackToPlayListCommand(stranger.Id, playList.Id, track.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.Empty(await StoredData.PlayListHasTracks.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new AddTrackToPlayListCommand(owner.Id, playList.Id, Guid.NewGuid()), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_TrackAlreadyInPlayList_ReturnsConflict()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, playList, track, new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = track.Id, Position = 0 });

            var result = await CreateHandler().Handle(new AddTrackToPlayListCommand(owner.Id, playList.Id, track.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
        }

        [Fact]
        public async Task Handle_TrackAddedConcurrently_ReturnsConflictAndKeepsOneLink()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, playList, track);

            StoreBeforeNextSave(new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = track.Id, Position = 0 });

            var result = await CreateHandler().Handle(new AddTrackToPlayListCommand(owner.Id, playList.Id, track.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.Equal(1, await Database.PlayListHasTracks.CountAsync(TestContext.Current.CancellationToken));
        }
    }
}
