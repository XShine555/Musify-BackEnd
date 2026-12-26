using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Shared
{
    public sealed class RemovingResourceTests : HandlerTestBase
    {
        CancellationToken Token => TestContext.Current.CancellationToken;

        [Fact]
        public async Task Owner_CannotEditATrackThatIsBeingRemoved()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, "Before", lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(owner, track);
            var trackAccess = new TrackAccess(Database);
            var pictureService = TestPictureServices.CreateTrack(
                Database, Substitute.For<IEventBus>(), Substitute.For<IStorageService>());

            object?[] results =
            [
                (await new ChangeTrackCommandHandler(Database, trackAccess, NoOpLogger<ChangeTrackCommandHandler>())
                    .Handle(new ChangeTrackCommand(owner.Id, track.Id, "After", [Genre.Pop]), Token)).Value,
                (await new ChangeTrackImageCommandHandler(Database, trackAccess, pictureService, NoOpLogger<ChangeTrackImageCommandHandler>())
                    .Handle(new ChangeTrackImageCommand(owner.Id, track.Id, Guid.NewGuid()), Token)).Value,
            ];

            Assert.All(results, result => Assert.IsType<Conflict>(result));
            Assert.Equal("Before", (await Database.Tracks.AsNoTracking().SingleAsync(Token)).Title);
        }

        [Fact]
        public async Task Owner_CannotEditAPlayListThatIsBeingRemoved()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, "Before", lifeCycleStatus: LifeCycleStatus.Removing);
            var linkedTrack = TestEntities.Track(owner);
            var newTrack = TestEntities.Track(owner);
            await SeedAsync(owner, playList, linkedTrack, newTrack, new PlayListHasTrack
            {
                PlayListId = playList.Id,
                TrackId = linkedTrack.Id,
                Position = 0,
                AddedAt = TestClock.Now
            });
            var playListAccess = new PlayListAccess(Database);
            var pictureService = TestPictureServices.CreatePlayList(
                Database, Substitute.For<IEventBus>(), Substitute.For<IStorageService>());

            object?[] results =
            [
                (await new ChangePlayListCommandHandler(Database, playListAccess, NoOpLogger<ChangePlayListCommandHandler>())
                    .Handle(new ChangePlayListCommand(owner.Id, playList.Id, "After", null, PlaylistVisibility.Private), Token)).Value,
                (await new ChangePlayListImageCommandHandler(Database, playListAccess, pictureService, NoOpLogger<ChangePlayListImageCommandHandler>())
                    .Handle(new ChangePlayListImageCommand(owner.Id, playList.Id, Guid.NewGuid()), Token)).Value,
                (await new AddTrackToPlayListCommandHandler(Database, playListAccess, NoOpLogger<AddTrackToPlayListCommandHandler>(), TestClock.Create())
                    .Handle(new AddTrackToPlayListCommand(owner.Id, playList.Id, newTrack.Id), Token)).Value,
                (await new RemoveTrackFromPlayListCommandHandler(Database, playListAccess, NoOpLogger<RemoveTrackFromPlayListCommandHandler>())
                    .Handle(new RemoveTrackFromPlayListCommand(owner.Id, playList.Id, linkedTrack.Id), Token)).Value,
            ];

            Assert.All(results, result => Assert.IsType<Conflict>(result));
            Assert.Equal("Before", (await Database.PlayLists.AsNoTracking().SingleAsync(Token)).Name);
            Assert.Equal(linkedTrack.Id, (await Database.PlayListHasTracks.AsNoTracking().SingleAsync(Token)).TrackId);
        }
    }
}
