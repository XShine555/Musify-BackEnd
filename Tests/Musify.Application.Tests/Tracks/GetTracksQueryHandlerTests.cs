using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class GetTracksQueryHandlerTests : HandlerTestBase
    {
        GetTracksQueryHandler CreateHandler() => new GetTracksQueryHandler(Database);

        [Fact]
        public async Task Handle_NoNameFilter_ReturnsEveryTrackAUserOwns()
        {
            var owner = TestEntities.User();
            var trackA = TestEntities.Track(owner, "Alpha");
            var trackB = TestEntities.Track(owner, "Beta");
            await SeedAsync(
                owner, trackA, trackB,
                new UserHasTrack { UserId = owner.Id, TrackId = trackA.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = trackB.Id });

            var result = await CreateHandler().Handle(new GetTracksQuery(Name: null, PageNumber: 1, PageSize: 10, RequestingUserId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(2, result.AssertSuccess<TracksSearchResponse>().TotalItemCount);
            Assert.Equal(2, result.AssertSuccess<TracksSearchResponse>().Items.Count);
        }

        [Fact]
        public async Task Handle_NameFilter_ReturnsOnlyMatchingTracks()
        {
            var owner = TestEntities.User();
            var match = TestEntities.Track(owner, "Bohemian Rhapsody");
            var other = TestEntities.Track(owner, "Imagine");
            await SeedAsync(
                owner, match, other,
                new UserHasTrack { UserId = owner.Id, TrackId = match.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = other.Id });

            var result = await CreateHandler().Handle(new GetTracksQuery(Name: "rhapsody", PageNumber: 1, PageSize: 10, RequestingUserId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var item = Assert.Single(result.AssertSuccess<TracksSearchResponse>().Items);
            Assert.Equal("Bohemian Rhapsody", item.Track.Title);
        }

        [Fact]
        public async Task Handle_GenreFilter_ReturnsOnlyTracksWithThatTag()
        {
            var owner = TestEntities.User();
            var rock = TestEntities.Track(owner, "Loud", tags: [Genre.Rock, Genre.Indie]);
            var jazz = TestEntities.Track(owner, "Smooth", tags: [Genre.Jazz]);
            await SeedAsync(
                owner, rock, jazz,
                new UserHasTrack { UserId = owner.Id, TrackId = rock.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = jazz.Id });

            var result = await CreateHandler().Handle(new GetTracksQuery(null, 1, 10, null, Genre.Indie), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var item = Assert.Single(result.AssertSuccess<TracksSearchResponse>().Items);
            Assert.Equal("Loud", item.Track.Title);
        }
    }
}
