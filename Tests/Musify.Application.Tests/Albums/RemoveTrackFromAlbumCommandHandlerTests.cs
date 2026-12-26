using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class RemoveTrackFromAlbumCommandHandlerTests : HandlerTestBase
    {
        RemoveTrackFromAlbumCommandHandler CreateHandler() =>
            new(Database, NoOpLogger<RemoveTrackFromAlbumCommandHandler>());

        [Fact]
        public async Task Handle_TrackInAlbum_RemovesItAndRenumbersTheRest()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            var first = TestEntities.Track(owner, "First");
            var second = TestEntities.Track(owner, "Second");
            var third = TestEntities.Track(owner, "Third");
            await SeedAsync(
                owner, album, first, second, third,
                new AlbumHasTrack { AddedAt = TestClock.Now, AlbumId = album.Id, TrackId = first.Id, TrackNumber = 1 },
                new AlbumHasTrack { AddedAt = TestClock.Now, AlbumId = album.Id, TrackId = second.Id, TrackNumber = 2 },
                new AlbumHasTrack { AddedAt = TestClock.Now, AlbumId = album.Id, TrackId = third.Id, TrackNumber = 3 });

            var result = await CreateHandler().Handle(new RemoveTrackFromAlbumCommand(owner.Id, album.Id, second.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var remaining = await Database.AlbumHasTracks
                .Where(link => link.AlbumId == album.Id)
                .OrderBy(link => link.TrackNumber)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal([first.Id, third.Id], remaining.Select(link => link.TrackId));
            Assert.Equal([1, 2], remaining.Select(link => link.TrackNumber));
        }

        [Fact]
        public async Task Handle_AlbumMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new RemoveTrackFromAlbumCommand(1, Guid.NewGuid(), Guid.NewGuid()), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndKeepsTheTrack()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var album = TestEntities.Album(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner, stranger, album, track,
                new AlbumHasTrack { AddedAt = TestClock.Now, AlbumId = album.Id, TrackId = track.Id, TrackNumber = 1 });

            var result = await CreateHandler().Handle(new RemoveTrackFromAlbumCommand(stranger.Id, album.Id, track.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.Single(await StoredData.AlbumHasTracks.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_TrackNotInAlbum_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, album);

            var result = await CreateHandler().Handle(new RemoveTrackFromAlbumCommand(owner.Id, album.Id, Guid.NewGuid()), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_AnotherTrackRemovedConcurrently_ReturnsConflict()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            var first = TestEntities.Track(owner);
            var second = TestEntities.Track(owner);
            await SeedAsync(
                owner, album, first, second,
                new AlbumHasTrack { AddedAt = TestClock.Now, AlbumId = album.Id, TrackId = first.Id, TrackNumber = 1 },
                new AlbumHasTrack { AddedAt = TestClock.Now, AlbumId = album.Id, TrackId = second.Id, TrackNumber = 2 });
            Database.SavingChanges += (_, _) => Database.AlbumHasTracks.Where(link => link.TrackId == second.Id).ExecuteDelete();

            var result = await CreateHandler().Handle(new RemoveTrackFromAlbumCommand(owner.Id, album.Id, first.Id), TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
        }

        [Fact]
        public async Task Handle_SaveFails_ReturnsFailure()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner, album, track,
                new AlbumHasTrack { AddedAt = TestClock.Now, AlbumId = album.Id, TrackId = track.Id, TrackNumber = 1 });
            Database.SavingChanges += (_, _) => throw new InvalidOperationException("The database is not available.");

            var result = await CreateHandler().Handle(new RemoveTrackFromAlbumCommand(owner.Id, album.Id, track.Id), TestContext.Current.CancellationToken);

            result.AssertError<Failure>();
        }
    }
}
