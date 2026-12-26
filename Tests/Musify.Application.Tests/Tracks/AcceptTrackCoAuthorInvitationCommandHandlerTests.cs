using Microsoft.EntityFrameworkCore;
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
    public sealed class AcceptTrackCoAuthorInvitationCommandHandlerTests : HandlerTestBase
    {
        AcceptTrackCoAuthorInvitationCommandHandler CreateHandler() => new AcceptTrackCoAuthorInvitationCommandHandler(
            Database,
            new NotificationPublisher(Database, TestClock.Create()),
            TestClock.Create(),
            NoOpLogger<AcceptTrackCoAuthorInvitationCommandHandler>());

        [Fact]
        public async Task Handle_PendingInvitee_BecomesAcceptedGetsTheTrackInTheLibraryAndNotifiesTheOwner()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var track = TestEntities.Track(owner, "Song");
            await SeedAsync(
                owner,
                invitee,
                track,
                TestEntities.TrackCoAuthor(track, invitee, owner, CoAuthorStatus.Pending));

            var result = await CreateHandler().Handle(
                new AcceptTrackCoAuthorInvitationCommand(invitee.Id, track.Id),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<CoAuthorMemberApplicationResponse>();
            Assert.Equal(CoAuthorStatus.Accepted, response.Status);
            Assert.Equal(TestClock.Now, response.AcceptedAt);

            var libraryEntry = await Database.UserHasTracks.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(invitee.Id, libraryEntry.UserId);
            Assert.Equal(track.Id, libraryEntry.TrackId);

            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(owner.Id, notification.RecipientUserId);
            Assert.Equal(invitee.Id, notification.ActorUserId);
            Assert.Equal(NotificationType.CoAuthorInvitationAccepted, notification.Type);
            Assert.Equal("Song", notification.ResourceName);
        }

        [Fact]
        public async Task Handle_AlreadyAccepted_ReturnsConflictWithoutDuplicatingTheLibraryEntry()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, coAuthor, track, TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateHandler().Handle(
                new AcceptTrackCoAuthorInvitationCommand(coAuthor.Id, track.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.False(await Database.UserHasTracks.AnyAsync(TestContext.Current.CancellationToken));
            Assert.False(await Database.Notifications.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_NoInvitation_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, stranger, track);

            var result = await CreateHandler().Handle(
                new AcceptTrackCoAuthorInvitationCommand(stranger.Id, track.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_InvitationOfAnotherUser_CannotBeAccepted()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var stranger = TestEntities.User(3, "stranger");
            var track = TestEntities.Track(owner);
            var invitation = TestEntities.TrackCoAuthor(track, invitee, owner, CoAuthorStatus.Pending);
            await SeedAsync(owner, invitee, stranger, track, invitation);

            var result = await CreateHandler().Handle(
                new AcceptTrackCoAuthorInvitationCommand(stranger.Id, track.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
            Assert.Equal(CoAuthorStatus.Pending, invitation.Status);
        }

        [Fact]
        public async Task Handle_AcceptedConcurrently_ReturnsConflictAndKeepsOneLibraryEntry()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, invitee, track, TestEntities.TrackCoAuthor(track, invitee, owner, CoAuthorStatus.Pending));

            Database.SavingChanges += (_, _) => Database.Database.ExecuteSql($"""
                INSERT INTO "UserHasTrack" ("Id", "UserId", "TrackId") VALUES ({Guid.NewGuid()}, {invitee.Id}, {track.Id})
                """);

            var result = await CreateHandler().Handle(
                new AcceptTrackCoAuthorInvitationCommand(invitee.Id, track.Id),
                TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
            Assert.Equal(1, await Database.UserHasTracks.CountAsync(TestContext.Current.CancellationToken));
        }
    }
}
