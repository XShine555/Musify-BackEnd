using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class InviteTrackCoAuthorCommandHandlerTests : HandlerTestBase
    {
        InviteTrackCoAuthorCommandHandler CreateHandler() => CreateHandler(TestConfigurations.CoAuthor());

        InviteTrackCoAuthorCommandHandler CreateHandler(CoAuthorConfiguration configuration) =>
            new InviteTrackCoAuthorCommandHandler(
                Database,
                new NotificationPublisher(Database, TestClock.Create()),
                configuration,
                TestClock.Create(),
                NoOpLogger<InviteTrackCoAuthorCommandHandler>());

        [Fact]
        public async Task Handle_Owner_CreatesAPendingInvitationAndNotifiesTheInvitee()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var track = TestEntities.Track(owner, "Song");
            await SeedAsync(owner, invitee, track);

            var result = await CreateHandler().Handle(
                new InviteTrackCoAuthorCommand(owner.Id, track.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<CoAuthorMemberApplicationResponse>();
            Assert.Equal(invitee.Id, response.UserId);
            Assert.Equal(CoAuthorStatus.Pending, response.Status);
            Assert.Equal(owner.Id, response.InvitedByUserId);
            Assert.Null(response.AcceptedAt);

            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(invitee.Id, notification.RecipientUserId);
            Assert.Equal(owner.Id, notification.ActorUserId);
            Assert.Equal(NotificationType.CoAuthorInvitationReceived, notification.Type);
            Assert.Equal(NotificationResourceKind.Track, notification.ResourceKind);
            Assert.Equal(track.Id, notification.ResourceId);
            Assert.Equal("Song", notification.ResourceName);
            Assert.Null(notification.ReadAt);
        }

        [Fact]
        public async Task Handle_Invitee_DoesNotGetTheTrackInTheLibraryBeforeAccepting()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, invitee, track);

            await CreateHandler().Handle(
                new InviteTrackCoAuthorCommand(owner.Id, track.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            Assert.False(await Database.UserHasTracks.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(
                new InviteTrackCoAuthorCommand(1, Guid.NewGuid(), 2),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_Stranger_ReturnsForbidden()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var invitee = TestEntities.User(3, "invitee");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, stranger, invitee, track);

            var result = await CreateHandler().Handle(
                new InviteTrackCoAuthorCommand(stranger.Id, track.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.False(await Database.TrackCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_AcceptedCoAuthor_CannotInviteOthers()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var invitee = TestEntities.User(3, "invitee");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, coAuthor, invitee, track, TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateHandler().Handle(
                new InviteTrackCoAuthorCommand(coAuthor.Id, track.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
        }

        [Fact]
        public async Task Handle_InvitingTheOwner_ReturnsValidationFailed()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new InviteTrackCoAuthorCommand(owner.Id, track.Id, owner.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task Handle_UnknownUser_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new InviteTrackCoAuthorCommand(owner.Id, track.Id, 99),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Theory]
        [InlineData(CoAuthorStatus.Pending)]
        [InlineData(CoAuthorStatus.Accepted)]
        public async Task Handle_AlreadyInvitedOrCoAuthor_ReturnsConflictWithoutNotifying(CoAuthorStatus status)
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, invitee, track, TestEntities.TrackCoAuthor(track, invitee, owner, status));

            var result = await CreateHandler().Handle(
                new InviteTrackCoAuthorCommand(owner.Id, track.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.False(await Database.Notifications.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_LimitReachedCountingPendingInvitations_ReturnsConflict()
        {
            var owner = TestEntities.User(1, "owner");
            var accepted = TestEntities.User(2, "accepted");
            var pending = TestEntities.User(3, "pending");
            var extra = TestEntities.User(4, "extra");
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                accepted,
                pending,
                extra,
                track,
                TestEntities.TrackCoAuthor(track, accepted, owner),
                TestEntities.TrackCoAuthor(track, pending, owner, CoAuthorStatus.Pending));

            var result = await CreateHandler(TestConfigurations.CoAuthor(maximumPerResource: 2)).Handle(
                new InviteTrackCoAuthorCommand(owner.Id, track.Id, extra.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
        }

        [Fact]
        public async Task Handle_TrackBeingRemoved_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var track = TestEntities.Track(owner, lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(owner, invitee, track);

            var result = await CreateHandler().Handle(
                new InviteTrackCoAuthorCommand(owner.Id, track.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_InvitedConcurrently_ReturnsConflictAndNotifiesOnce()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, invitee, track);
            StoreBeforeNextSave(TestEntities.TrackCoAuthor(track, invitee, owner, CoAuthorStatus.Pending));

            var result = await CreateHandler().Handle(
                new InviteTrackCoAuthorCommand(owner.Id, track.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
            Assert.Single(await StoredData.TrackCoAuthors.ToListAsync(TestContext.Current.CancellationToken));
            Assert.Empty(await StoredData.Notifications.ToListAsync(TestContext.Current.CancellationToken));
        }
    }
}
