using Microsoft.EntityFrameworkCore;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class RejectTrackCoAuthorInvitationCommandHandlerTests : HandlerTestBase
    {
        RejectTrackCoAuthorInvitationCommandHandler CreateHandler() => new RejectTrackCoAuthorInvitationCommandHandler(
            Database,
            new NotificationPublisher(Database, TestClock.Create()),
            NoOpLogger<RejectTrackCoAuthorInvitationCommandHandler>());

        [Fact]
        public async Task Handle_PendingInvitee_DeletesTheInvitationAndNotifiesTheOwner()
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
                new RejectTrackCoAuthorInvitationCommand(invitee.Id, track.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.TrackCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(owner.Id, notification.RecipientUserId);
            Assert.Equal(NotificationType.CoAuthorInvitationRejected, notification.Type);
        }

        [Fact]
        public async Task Handle_AlreadyAccepted_ReturnsConflictAndKeepsTheCoAuthor()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, coAuthor, track, TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateHandler().Handle(
                new RejectTrackCoAuthorInvitationCommand(coAuthor.Id, track.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.True(await Database.TrackCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_NoInvitation_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new RejectTrackCoAuthorInvitationCommand(9, track.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
