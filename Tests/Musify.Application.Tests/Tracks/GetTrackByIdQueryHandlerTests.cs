using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Albums;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class GetTrackByIdQueryHandlerTests : HandlerTestBase
    {
        GetTrackByIdQueryHandler CreateHandler() => new GetTrackByIdQueryHandler(Database);

        [Fact]
        public async Task Handle_LocalTrack_ReturnsItWithOwnerAsArtist()
        {
            var owner = TestEntities.User(1, "artist-name");
            var track = TestEntities.Track(owner, "My Song");
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(new GetTrackByIdQuery(track.Id, RequestingUserId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("My Song", result.AssertSuccess<TrackApplicationResponse>().Title);
            Assert.Equal(owner.Name, result.AssertSuccess<TrackApplicationResponse>().Artist);
            var localResponse = Assert.IsType<TrackApplicationResponse>(result.Value);
            Assert.Equal(owner.Id, localResponse.OwnerUserId);
        }

        [Fact]
        public async Task Handle_TrackInSeveralAlbums_ListsActiveAlbumsInTheOrderItWasAdded()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            var first = TestEntities.Album(owner.Id, "First");
            var second = TestEntities.Album(owner.Id, "Second");
            var removed = TestEntities.Album(owner.Id, "Removed");
            removed.LifeCycleStatus = LifeCycleStatus.Removing;
            var addedAt = new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc);
            await SeedAsync(
                owner, track, first, second, removed,
                new AlbumHasTrack { AlbumId = second.Id, TrackId = track.Id, AddedAt = addedAt.AddDays(1) },
                new AlbumHasTrack { AlbumId = first.Id, TrackId = track.Id, AddedAt = addedAt },
                new AlbumHasTrack { AlbumId = removed.Id, TrackId = track.Id, AddedAt = addedAt });

            var result = await CreateHandler().Handle(new GetTrackByIdQuery(track.Id, RequestingUserId: null), TestContext.Current.CancellationToken);

            Assert.Equal(["First", "Second"], result.AssertSuccess<TrackApplicationResponse>().Albums.Select(album => album.Title));
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetTrackByIdQuery(Guid.NewGuid(), RequestingUserId: null), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_ListensCount_OnlyCountsCountedListens()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner, track,
                TestEntities.ListeningHistory(owner.Id, track.Id, playedSeconds: 100),
                TestEntities.ListeningHistory(owner.Id, track.Id, playedSeconds: 100),
                TestEntities.ListeningHistory(owner.Id, track.Id, playedSeconds: 1, isCounted: false));

            var result = await CreateHandler().Handle(new GetTrackByIdQuery(track.Id, RequestingUserId: null), TestContext.Current.CancellationToken);

            Assert.Equal(2, result.AssertSuccess<TrackApplicationResponse>().ListensCount);
        }
    }
}
