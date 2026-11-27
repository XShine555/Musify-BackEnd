using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Administration
{
    public sealed class AdminRemoveCoAuthorCommandHandlerTests : HandlerTestBase
    {
        AdminRemoveTrackCoAuthorCommandHandler CreateTrackHandler() => new AdminRemoveTrackCoAuthorCommandHandler(
            Database,
            new AdminActivityRecorder(Database, TestClock.Create()),
            new NotificationPublisher(Database, TestClock.Create()),
            NoOpLogger<AdminRemoveTrackCoAuthorCommandHandler>());

        AdminRemovePlayListCoAuthorCommandHandler CreatePlayListHandler() =>
            new AdminRemovePlayListCoAuthorCommandHandler(
                Database,
                new AdminActivityRecorder(Database, TestClock.Create()),
                new NotificationPublisher(Database, TestClock.Create()),
                NoOpLogger<AdminRemovePlayListCoAuthorCommandHandler>());

        [Fact]
        public async Task Track_AcceptedCoAuthor_IsRemovedWithTheLibraryEntryLoggedAndNotified()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var administrator = TestEntities.User(3, "administrator");
            var track = TestEntities.Track(owner, "Song");
            await SeedAsync(
                owner,
                coAuthor,
                administrator,
                track,
                new UserHasTrack { UserId = coAuthor.Id, TrackId = track.Id },
                TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateTrackHandler().Handle(
                new AdminRemoveTrackCoAuthorCommand(administrator.Id, track.Id, coAuthor.Id, "Abuse report"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.TrackCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
            Assert.False(await Database.UserHasTracks.AnyAsync(TestContext.Current.CancellationToken));
            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(AdminChange.CoAuthorRemoved, activity.Change);
            Assert.Equal(AdminResourceKind.Track, activity.ResourceKind);
            Assert.Equal(track.Id, activity.ResourceId);
            Assert.Equal("Abuse report", activity.Reason);
            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(coAuthor.Id, notification.RecipientUserId);
            Assert.Equal(administrator.Id, notification.ActorUserId);
            Assert.Equal(NotificationType.CoAuthorRemoved, notification.Type);
        }

        [Fact]
        public async Task Track_PendingInvitation_IsCancelledWithoutANewNotification()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var administrator = TestEntities.User(3, "administrator");
            var track = TestEntities.Track(owner);
            await SeedAsync(
                owner,
                invitee,
                administrator,
                track,
                TestEntities.TrackCoAuthor(track, invitee, owner, CoAuthorStatus.Pending));

            var result = await CreateTrackHandler().Handle(
                new AdminRemoveTrackCoAuthorCommand(administrator.Id, track.Id, invitee.Id, "Spam"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.TrackCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
            Assert.False(await Database.Notifications.AnyAsync(TestContext.Current.CancellationToken));
            Assert.Equal(AdminChange.CoAuthorRemoved, (await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken)).Change);
        }

        [Fact]
        public async Task Track_BlankReason_ReturnsValidationFailedAndKeepsTheCoAuthor()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, coAuthor, track, TestEntities.TrackCoAuthor(track, coAuthor, owner));

            var result = await CreateTrackHandler().Handle(
                new AdminRemoveTrackCoAuthorCommand(owner.Id, track.Id, coAuthor.Id, " "),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
            Assert.True(await Database.TrackCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Track_UserNotACoAuthor_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateTrackHandler().Handle(
                new AdminRemoveTrackCoAuthorCommand(owner.Id, track.Id, 9, "Reason"),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task PlayList_AcceptedCoAuthor_IsRemovedLoggedAndNotified()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var administrator = TestEntities.User(3, "administrator");
            var playList = TestEntities.PlayList(owner.Id, "Road Trip");
            await SeedAsync(
                owner,
                coAuthor,
                administrator,
                playList,
                TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await CreatePlayListHandler().Handle(
                new AdminRemovePlayListCoAuthorCommand(administrator.Id, playList.Id, coAuthor.Id, "Abuse report"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.PlayListCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(AdminChange.CoAuthorRemoved, activity.Change);
            Assert.Equal(AdminResourceKind.PlayList, activity.ResourceKind);
            Assert.Equal("Road Trip", activity.ResourceName);
            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(coAuthor.Id, notification.RecipientUserId);
            Assert.Equal(NotificationType.CoAuthorRemoved, notification.Type);
        }

        [Fact]
        public async Task PlayList_PendingInvitation_IsCancelled()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var administrator = TestEntities.User(3, "administrator");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(
                owner,
                invitee,
                administrator,
                playList,
                TestEntities.PlayListCoAuthor(playList, invitee, owner, CoAuthorStatus.Pending));

            var result = await CreatePlayListHandler().Handle(
                new AdminRemovePlayListCoAuthorCommand(administrator.Id, playList.Id, invitee.Id, "Spam"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.PlayListCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task PlayList_BlankReason_ReturnsValidationFailed()
        {
            var result = await CreatePlayListHandler().Handle(
                new AdminRemovePlayListCoAuthorCommand(1, Guid.NewGuid(), 2, ""),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task AdminLists_ExposeAcceptedCoAuthorsOnly()
        {
            var owner = TestEntities.User(1, "owner");
            var accepted = TestEntities.User(2, "accepted");
            var pending = TestEntities.User(3, "pending");
            var track = TestEntities.Track(owner);
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(
                owner,
                accepted,
                pending,
                track,
                playList,
                TestEntities.TrackCoAuthor(track, accepted, owner),
                TestEntities.TrackCoAuthor(track, pending, owner, CoAuthorStatus.Pending),
                TestEntities.PlayListCoAuthor(playList, accepted, owner),
                TestEntities.PlayListCoAuthor(playList, pending, owner, CoAuthorStatus.Pending));

            var tracks = await new GetAdminTracksQueryHandler(Database).Handle(
                new GetAdminTracksQuery(null, null, null, null, 1, 10),
                TestContext.Current.CancellationToken);
            var playLists = await new GetAdminPlayListsQueryHandler(Database).Handle(
                new GetAdminPlayListsQuery(null, 1, 10),
                TestContext.Current.CancellationToken);

            var trackItem = Assert.Single(tracks.AssertSuccess<PaginatedResponse<AdminTrackApplicationResponse>>().Items);
            Assert.Equal(accepted.Id, Assert.Single(trackItem.CoAuthors).UserId);
            var playListItem = Assert.Single(playLists.AssertSuccess<PaginatedResponse<AdminPlayListApplicationResponse>>().Items);
            Assert.Equal(accepted.Id, Assert.Single(playListItem.CoAuthors).UserId);
        }
    }
}
