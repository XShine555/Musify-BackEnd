using Musify.Application.Shared;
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
    public sealed class GetTracksByUserIdQueryHandlerTests : HandlerTestBase
    {
        GetTracksByUserIdQueryHandler CreateHandler() => new GetTracksByUserIdQueryHandler(Database);

        [Fact]
        public async Task Handle_ReturnsTracksCreatedByTheUserRegardlessOfLibraryAssociations()
        {
            var owner = TestEntities.User(1, "owner");
            var other = TestEntities.User(2, "other");
            var mine = TestEntities.Track(owner, "Mine");
            var theirs = TestEntities.Track(other, "Theirs");
            await SeedAsync(
                owner, other, mine, theirs,
                new UserHasTrack { UserId = owner.Id, TrackId = theirs.Id });

            var result = await CreateHandler().Handle(
                new GetTracksByUserIdQuery(owner.Id, null, 1, 10, null, null, null, null),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>();
            Assert.Equal(1, page.TotalItemCount);
            Assert.Equal(mine.Id, Assert.Single(page.Items).Id);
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

            var asOwner = await CreateHandler().Handle(
                new GetTracksByUserIdQuery(owner.Id, null, 1, 10, owner.Id, null, null, null),
                TestContext.Current.CancellationToken);
            var asOther = await CreateHandler().Handle(
                new GetTracksByUserIdQuery(owner.Id, null, 1, 10, 99, null, null, null),
                TestContext.Current.CancellationToken);

            Assert.Equal(["Active", "Failed"], asOwner.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items.Select(track => track.Title).Order());
            Assert.Equal(["Active"], asOther.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items.Select(track => track.Title));
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-5, 1)]
        public async Task Handle_NonPositivePageNumber_FallsBackToFirstPage(int requestedPageNumber, int expectedPageNumber)
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track, new UserHasTrack { UserId = owner.Id, TrackId = track.Id });

            var result = await CreateHandler().Handle(
                new GetTracksByUserIdQuery(owner.Id, null, requestedPageNumber, 10, null, null, null, null),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(expectedPageNumber, result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().PageNumber);
        }

        [Fact]
        public async Task Handle_FiltersBeforeCountingAndReturnsStablePages()
        {
            var owner = TestEntities.User(1, "Night Artist");
            var other = TestEntities.User(2, "Other Night Artist");
            var first = TestEntities.Track(owner, "First", tags: [Genre.Rock]);
            first.Id = Guid.Parse("00000000-0000-0000-0000-000000000001");
            Assert.Single(first.Tags).TrackId = first.Id;
            var second = TestEntities.Track(owner, "Second", tags: [Genre.Rock]);
            second.Id = Guid.Parse("00000000-0000-0000-0000-000000000002");
            Assert.Single(second.Tags).TrackId = second.Id;
            var linked = TestEntities.Track(other, "Linked", tags: [Genre.Rock]);
            var wrongGenre = TestEntities.Track(owner, "Different genre", tags: [Genre.Pop]);
            var pending = TestEntities.Track(owner, "Pending", audio: TestEntities.PendingAudio(), tags: [Genre.Rock]);

            await SeedAsync(owner, other, second, first, linked, wrongGenre, pending);
            await SeedAsync(
                new UserHasTrack { UserId = owner.Id, TrackId = second.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = first.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = linked.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = wrongGenre.Id },
                new UserHasTrack { UserId = owner.Id, TrackId = pending.Id });

            var query = new GetTracksByUserIdQuery(
                owner.Id, null, 1, 1, owner.Id, " night artist ", Genre.Rock, ProcessingStatus.Completed);
            var cancellationToken = TestContext.Current.CancellationToken;
            var firstPage = (await CreateHandler().Handle(query, cancellationToken))
                .AssertSuccess<PaginatedResponse<TrackApplicationResponse>>();
            var secondPage = (await CreateHandler().Handle(query with { PageNumber = 2 }, cancellationToken))
                .AssertSuccess<PaginatedResponse<TrackApplicationResponse>>();

            Assert.Equal(2, firstPage.TotalItemCount);
            Assert.True(firstPage.HasNextPage);
            Assert.Equal(first.Id, Assert.Single(firstPage.Items).Id);
            Assert.False(secondPage.HasNextPage);
            Assert.Equal(second.Id, Assert.Single(secondPage.Items).Id);
        }
    }
}
