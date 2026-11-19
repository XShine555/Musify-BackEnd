using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class GetTracksByUserIdQueryHandlerTests : HandlerTestBase
    {
        GetTracksByUserIdQueryHandler CreateHandler() => new GetTracksByUserIdQueryHandler(Database);

        [Fact]
        public async Task Handle_ReturnsOnlyTracksLinkedToThatUser()
        {
            var owner = TestEntities.User(1, "owner");
            var other = TestEntities.User(2, "other");
            var mine = TestEntities.Track(owner, "Mine");
            var theirs = TestEntities.Track(other, "Theirs");
            await SeedAsync(
                owner, other, mine, theirs,
                new UserHasTrack { UserId = owner.Id, TrackId = mine.Id },
                new UserHasTrack { UserId = other.Id, TrackId = theirs.Id });

            var result = await CreateHandler().Handle(new GetTracksByUserIdQuery(owner.Id, Name: null, PageNumber: 1, PageSize: 10), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var track = Assert.Single(result.AssertSuccess().Items);
            Assert.Equal("Mine", track.Title);
        }

        [Fact]
        public async Task Handle_OwnerSeesFailedTracksButNotRemovingOnes_OthersSeeOnlyActive()
        {
            var owner = TestEntities.User(1, "owner");
            var active = TestEntities.Track(owner, "Active");
            var failed = TestEntities.Track(owner, "Failed");
            failed.LifeCycleStatus = LifeCycleStatus.Failed;
            var removing = TestEntities.Track(owner, "Removing");
            removing.LifeCycleStatus = LifeCycleStatus.Removing;
            await SeedAsync(
                owner, active, failed, removing,
                new UserHasTrack { UserId = owner.Id, TrackId = active.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = failed.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = removing.Id });

            var asOwner = await CreateHandler().Handle(new GetTracksByUserIdQuery(owner.Id, Name: null, PageNumber: 1, PageSize: 10, RequestingUserId: owner.Id), TestContext.Current.CancellationToken);
            var asOther = await CreateHandler().Handle(new GetTracksByUserIdQuery(owner.Id, Name: null, PageNumber: 1, PageSize: 10, RequestingUserId: 99), TestContext.Current.CancellationToken);

            Assert.Equal(["Active", "Failed"], asOwner.AssertSuccess().Items.Select(track => track.Title).Order());
            Assert.Equal(["Active"], asOther.AssertSuccess().Items.Select(track => track.Title));
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-5, 1)]
        public async Task Handle_NonPositivePageNumber_FallsBackToFirstPage(int requestedPageNumber, int expectedPageNumber)
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track, new UserHasTrack { UserId = owner.Id, TrackId = track.Id });

            var result = await CreateHandler().Handle(new GetTracksByUserIdQuery(owner.Id, Name: null, PageNumber: requestedPageNumber, PageSize: 10), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(expectedPageNumber, result.AssertSuccess().PageNumber);
        }
    }
}
