using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class GetFeaturedPlayListQueryHandlerTests : HandlerTestBase
    {
        GetFeaturedPlayListQueryHandler CreateHandler() => new GetFeaturedPlayListQueryHandler(Database);

        static PlayList FeaturedPlayList(long ownerUserId, PlaylistVisibility visibility)
        {
            var playList = TestEntities.PlayList(ownerUserId, "Featured", visibility: visibility);
            playList.FeaturedAt = TestClock.Now;

            return playList;
        }

        [Fact]
        public async Task Handle_FeaturedPlayList_ReturnsItsTotalsAndMostPlayedTracks()
        {
            var owner = TestEntities.User(1, "ana");
            var playList = FeaturedPlayList(owner.Id, PlaylistVisibility.Public);
            var quiet = TestEntities.Track(owner, "Quiet", durationSeconds: 60);
            var popular = TestEntities.Track(owner, "Popular", durationSeconds: 90);
            var removing = TestEntities.Track(owner, "Removing", lifeCycleStatus: LifeCycleStatus.Removing);
            var elsewhere = TestEntities.Track(owner, "Elsewhere");
            await SeedAsync(
                owner, playList, quiet, popular, removing, elsewhere,
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = quiet.Id, Position = 0 },
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = popular.Id, Position = 1 },
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = removing.Id, Position = 2 },
                TestEntities.ListeningHistory(owner.Id, popular.Id),
                TestEntities.ListeningHistory(owner.Id, elsewhere.Id));

            var result = await CreateHandler().Handle(
                new GetFeaturedPlayListQuery(RequestingUserId: null),
                TestContext.Current.CancellationToken);

            var featured = result.AssertSuccess<FeaturedPlayListApplicationResponse>();
            Assert.Equal(playList.Id, featured.PlayList.Id);
            Assert.Equal("ana", featured.PlayList.OwnerName);
            Assert.Equal(2, featured.PlayList.TrackCount);
            Assert.Equal(150, featured.DurationSeconds);
            Assert.Equal(["Popular", "Quiet"], featured.MostPlayedTracks.Select(track => track.Title));
        }

        [Fact]
        public async Task Handle_NothingFeaturedOrMadePrivate_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            await SeedAsync(
                owner,
                TestEntities.PlayList(owner.Id, "Public", visibility: PlaylistVisibility.Public),
                FeaturedPlayList(owner.Id, PlaylistVisibility.Private));

            var result = await CreateHandler().Handle(
                new GetFeaturedPlayListQuery(owner.Id),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }
    }
}
