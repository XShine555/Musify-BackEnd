using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class GetTrackCoAuthorsQueryHandlerTests : HandlerTestBase
    {
        GetTrackCoAuthorsQueryHandler CreateHandler() =>
            new GetTrackCoAuthorsQueryHandler(Database, new TrackAccess(Database));

        [Fact]
        public async Task Handle_OwnerAndCoAuthor_SeeAcceptedAndPendingMembers()
        {
            var owner = TestEntities.User(1, "owner");
            var accepted = TestEntities.User(2, "accepted");
            var pending = TestEntities.User(3, "pending");
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                accepted,
                pending,
                track,
                TestEntities.TrackCoAuthor(track, accepted, owner),
                TestEntities.TrackCoAuthor(track, pending, owner, CoAuthorStatus.Pending));

            var asOwner = await CreateHandler().Handle(
                new GetTrackCoAuthorsQuery(owner.Id, track.Id),
                TestContext.Current.CancellationToken);
            var asCoAuthor = await CreateHandler().Handle(
                new GetTrackCoAuthorsQuery(accepted.Id, track.Id),
                TestContext.Current.CancellationToken);

            Assert.Equal(2, asOwner.AssertSuccess<CoAuthorMembersApplicationResponse>().Items.Count);
            Assert.Equal(2, asCoAuthor.AssertSuccess<CoAuthorMembersApplicationResponse>().Items.Count);
        }

        [Fact]
        public async Task Handle_PendingInviteeAndStranger_ReturnForbidden()
        {
            var owner = TestEntities.User(1, "owner");
            var pending = TestEntities.User(2, "pending");
            var stranger = TestEntities.User(3, "stranger");
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                pending,
                stranger,
                track,
                TestEntities.TrackCoAuthor(track, pending, owner, CoAuthorStatus.Pending));

            var asPending = await CreateHandler().Handle(
                new GetTrackCoAuthorsQuery(pending.Id, track.Id),
                TestContext.Current.CancellationToken);
            var asStranger = await CreateHandler().Handle(
                new GetTrackCoAuthorsQuery(stranger.Id, track.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(asPending.Value);
            Assert.IsAssignableFrom<Forbidden>(asStranger.Value);
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(
                new GetTrackCoAuthorsQuery(1, Guid.NewGuid()),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
