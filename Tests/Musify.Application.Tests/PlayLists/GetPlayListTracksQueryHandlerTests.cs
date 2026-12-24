using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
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
    public sealed class GetPlayListTracksQueryHandlerTests : HandlerTestBase
    {
        GetPlayListTracksQueryHandler CreateHandler() => new GetPlayListTracksQueryHandler(Database, new PlayListAccess(Database));

        [Fact]
        public async Task Handle_TracksOrderedByPosition_ReturnsThemInOrder()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var second = TestEntities.Track(owner, "Second");
            var first = TestEntities.Track(owner, "First");
            await SeedAsync(
                owner, playList, second, first,
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = second.Id, Position = 1 },
                new PlayListHasTrack { AddedAt = TestClock.Now.AddDays(-1), PlayListId = playList.Id, TrackId = first.Id, Position = 0 });

            var result = await CreateHandler().Handle(new GetPlayListTracksQuery(playList.Id, PageNumber: 1, PageSize: 10, RequestingUserId: owner.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var items = result.AssertSuccess<PaginatedResponse<AddedTrackApplicationResponse>>().Items;
            Assert.Equal(["First", "Second"], items.Select(item => item.Track.Title));
            Assert.Equal([TestClock.Now.AddDays(-1), TestClock.Now], items.Select(item => item.AddedAt));
        }

        [Fact]
        public async Task Handle_PrivatePlayListRequestedByStranger_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Private);
            await SeedAsync(owner, playList);

            var anonymous = await CreateHandler().Handle(new GetPlayListTracksQuery(playList.Id, PageNumber: 1, PageSize: 10, RequestingUserId: null), TestContext.Current.CancellationToken);
            var stranger = await CreateHandler().Handle(new GetPlayListTracksQuery(playList.Id, PageNumber: 1, PageSize: 10, RequestingUserId: owner.Id + 1), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(anonymous.Value);
            Assert.IsAssignableFrom<NotFound>(stranger.Value);
        }

        [Fact]
        public async Task Handle_PublicPlayListRequestedAnonymously_ReturnsOnlyActiveTracks()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Public);
            var active = TestEntities.Track(owner, "Active");
            var removing = TestEntities.Track(owner, "Removing");
            removing.LifeCycleStatus = LifeCycleStatus.Removing;
            await SeedAsync(
                owner, playList, active, removing,
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = active.Id, Position = 0 },
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = removing.Id, Position = 1 });

            var result = await CreateHandler().Handle(new GetPlayListTracksQuery(playList.Id, PageNumber: 1, PageSize: 10, RequestingUserId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(["Active"], result.AssertSuccess<PaginatedResponse<AddedTrackApplicationResponse>>().Items.Select(item => item.Track.Title));
        }

        [Fact]
        public async Task Handle_PlayListMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetPlayListTracksQuery(Guid.NewGuid(), PageNumber: 1, PageSize: 10, RequestingUserId: null), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
