using Microsoft.EntityFrameworkCore;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class RemoveTrackCoAuthorCommandHandlerTests : HandlerTestBase
    {
        RemoveTrackCoAuthorCommandHandler CreateHandler() => new RemoveTrackCoAuthorCommandHandler(
            Database,
            new NotificationPublisher(Database, TestClock.Create()),
            NoOpLogger<RemoveTrackCoAuthorCommandHandler>());

        [Fact]
        public async Task Handle_OwnerRemovesAcceptedCoAuthor_DeletesRowAndLibraryEntryAndNotifiesTheCoAuthor()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var track = TestEntities.Track(owner, "Song");
            await SeedAsync(
                owner,
                coAuthor,
                track,
                new UserHasTrack { UserId = owner.Id, TrackId = track.Id },
                new UserHasTrack { UserId = coAuthor.Id, TrackId = track.Id },
                TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateHandler().Handle(
                new RemoveTrackCoAuthorCommand(owner.Id, track.Id, coAuthor.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.TrackCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
            var libraryEntry = await Database.UserHasTracks.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(owner.Id, libraryEntry.UserId);
            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(coAuthor.Id, notification.RecipientUserId);
            Assert.Equal(owner.Id, notification.ActorUserId);
            Assert.Equal(NotificationType.CoAuthorRemoved, notification.Type);
        }

        [Fact]
        public async Task Handle_CoAuthorLeaves_DeletesRowAndLibraryEntryAndNotifiesTheOwner()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var track = TestEntities.Track(owner, "Song");
            await SeedAsync(
                owner,
                coAuthor,
                track,
                new UserHasTrack { UserId = coAuthor.Id, TrackId = track.Id },
                TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateHandler().Handle(
                new RemoveTrackCoAuthorCommand(coAuthor.Id, track.Id, coAuthor.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.TrackCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
            Assert.False(await Database.UserHasTracks.AnyAsync(TestContext.Current.CancellationToken));
            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(owner.Id, notification.RecipientUserId);
            Assert.Equal(coAuthor.Id, notification.ActorUserId);
            Assert.Equal(NotificationType.CoAuthorLeft, notification.Type);
        }

        [Fact]
        public async Task Handle_OwnerCancelsPendingInvitation_DeletesRowAndWithdrawsTheInvitationNotification()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var track = TestEntities.Track(owner);
            var invitationNotification = TestEntities.Notification(invitee, owner);
            invitationNotification.ResourceId = track.Id;
            await SeedAsync(
                owner,
                invitee,
                track,
                TestEntities.TrackCoAuthor(track, invitee, owner, CoAuthorStatus.Pending),
                invitationNotification);

            var result = await CreateHandler().Handle(
                new RemoveTrackCoAuthorCommand(owner.Id, track.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.TrackCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
            Assert.False(await Database.Notifications.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_CoAuthorRemovesAnotherCoAuthor_ReturnsForbidden()
        {
            var owner = TestEntities.User(1, "owner");
            var first = TestEntities.User(2, "first");
            var second = TestEntities.User(3, "second");
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                first,
                second,
                track,
                TestEntities.TrackCoAuthor(track, first, owner),
                TestEntities.TrackCoAuthor(track, second, owner));

            var result = await CreateHandler().Handle(
                new RemoveTrackCoAuthorCommand(first.Id, track.Id, second.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.Equal(2, await Database.TrackCoAuthors.CountAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_PendingInviteeDeletesOwnInvitation_ReturnsForbidden()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                invitee,
                track,
                TestEntities.TrackCoAuthor(track, invitee, owner, CoAuthorStatus.Pending));

            var result = await CreateHandler().Handle(
                new RemoveTrackCoAuthorCommand(invitee.Id, track.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
        }

        [Fact]
        public async Task Handle_OwnerIsNeverAStoredCoAuthor_SoRemovingTheOwnerReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, coAuthor, track, TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateHandler().Handle(
                new RemoveTrackCoAuthorCommand(coAuthor.Id, track.Id, owner.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
            Assert.Equal(owner.Id, (await Database.Tracks.SingleAsync(TestContext.Current.CancellationToken)).OwnerUserId);
        }

        [Fact]
        public async Task Handle_UserNotInvited_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new RemoveTrackCoAuthorCommand(owner.Id, track.Id, 9),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
