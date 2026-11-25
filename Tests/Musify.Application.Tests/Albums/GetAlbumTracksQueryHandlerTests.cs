using Musify.Application.Albums;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class GetAlbumTracksQueryHandlerTests : HandlerTestBase
    {
        GetAlbumTracksQueryHandler CreateHandler() => new GetAlbumTracksQueryHandler(Database);

        [Fact]
        public async Task Handle_AlbumWithTracks_ReturnsThemOrderedByTrackNumber()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            var second = TestEntities.Track(owner, "Second");
            var first = TestEntities.Track(owner, "First");
            await SeedAsync(
                owner, album, second, first,
                new AlbumHasTrack { AddedAt = TestClock.Now, AlbumId = album.Id, TrackId = second.Id, TrackNumber = 2 },
                new AlbumHasTrack { AddedAt = TestClock.Now, AlbumId = album.Id, TrackId = first.Id, TrackNumber = 1 });

            var result = await CreateHandler().Handle(new GetAlbumTracksQuery(album.Id, PageNumber: 1, PageSize: 10, RequestingUserId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(["First", "Second"], result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items.Select(track => track.Title));
        }

        [Fact]
        public async Task Handle_AlbumMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetAlbumTracksQuery(Guid.NewGuid(), PageNumber: 1, PageSize: 10, RequestingUserId: null), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
