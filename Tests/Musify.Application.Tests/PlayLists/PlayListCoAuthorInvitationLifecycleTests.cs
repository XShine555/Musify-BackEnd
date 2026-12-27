using Microsoft.EntityFrameworkCore;
using Musify.Application.Notifications.Services;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class PlayListCoAuthorInvitationLifecycleTests : HandlerTestBase
    {
        NotificationPublisher Publisher => new NotificationPublisher(Database, TestClock.Create());

        AcceptPlayListCoAuthorInvitationCommandHandler CreateAcceptHandler() =>
            new AcceptPlayListCoAuthorInvitationCommandHandler(
                Database,
                Publisher,
                TestClock.Create(),
                NoOpLogger<AcceptPlayListCoAuthorInvitationCommandHandler>());

        RejectPlayListCoAuthorInvitationCommandHandler CreateRejectHandler() =>
            new RejectPlayListCoAuthorInvitationCommandHandler(
                Database,
                Publisher,
                NoOpLogger<RejectPlayListCoAuthorInvitationCommandHandler>());

        RemovePlayListCoAuthorCommandHandler CreateRemoveHandler() =>
            new RemovePlayListCoAuthorCommandHandler(
                TestCoAuthorRemovers.CreatePlayList(Database),
                NoOpLogger<RemovePlayListCoAuthorCommandHandler>());

        GetPlayListCoAuthorsQueryHandler CreateListHandler() =>
            new GetPlayListCoAuthorsQueryHandler(Database, new PlayListAccess(Database));

        [Fact]
        public async Task Accept_PendingInvitee_BecomesAcceptedAndNotifiesTheOwner()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var playList = TestEntities.PlayList(owner.Id, "Road Trip");
            await SeedAsync(
                owner,
                invitee,
                playList,
                TestEntities.PlayListCoAuthor(playList, invitee, owner, CoAuthorStatus.Pending));

            var result = await CreateAcceptHandler().Handle(
                new AcceptPlayListCoAuthorInvitationCommand(invitee.Id, playList.Id),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<CoAuthorMemberApplicationResponse>();
            Assert.Equal(CoAuthorStatus.Accepted, response.Status);
            Assert.Equal(TestClock.Now, response.AcceptedAt);
            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(owner.Id, notification.RecipientUserId);
            Assert.Equal(NotificationType.CoAuthorInvitationAccepted, notification.Type);
            Assert.Equal(NotificationResourceKind.PlayList, notification.ResourceKind);
        }

        [Fact]
        public async Task Accept_AlreadyAccepted_ReturnsConflict()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, coAuthor, playList, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await CreateAcceptHandler().Handle(
                new AcceptPlayListCoAuthorInvitationCommand(coAuthor.Id, playList.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
        }

        [Fact]
        public async Task Accept_NoInvitation_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, stranger, playList);

            var result = await CreateAcceptHandler().Handle(
                new AcceptPlayListCoAuthorInvitationCommand(stranger.Id, playList.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Reject_PendingInvitee_DeletesTheInvitationAndNotifiesTheOwner()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(
                owner,
                invitee,
                playList,
                TestEntities.PlayListCoAuthor(playList, invitee, owner, CoAuthorStatus.Pending));

            var result = await CreateRejectHandler().Handle(
                new RejectPlayListCoAuthorInvitationCommand(invitee.Id, playList.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.PlayListCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(NotificationType.CoAuthorInvitationRejected, notification.Type);
            Assert.Equal(owner.Id, notification.RecipientUserId);
        }

        [Fact]
        public async Task Reject_AlreadyAccepted_ReturnsConflict()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, coAuthor, playList, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await CreateRejectHandler().Handle(
                new RejectPlayListCoAuthorInvitationCommand(coAuthor.Id, playList.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
        }

        [Fact]
        public async Task Remove_OwnerRemovesAcceptedCoAuthor_DeletesTheRowAndNotifiesTheCoAuthor()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, coAuthor, playList, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await CreateRemoveHandler().Handle(
                new RemovePlayListCoAuthorCommand(owner.Id, playList.Id, coAuthor.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.PlayListCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(coAuthor.Id, notification.RecipientUserId);
            Assert.Equal(NotificationType.CoAuthorRemoved, notification.Type);
        }

        [Fact]
        public async Task Remove_CoAuthorLeaves_NotifiesTheOwner()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, coAuthor, playList, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await CreateRemoveHandler().Handle(
                new RemovePlayListCoAuthorCommand(coAuthor.Id, playList.Id, coAuthor.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(owner.Id, notification.RecipientUserId);
            Assert.Equal(coAuthor.Id, notification.ActorUserId);
            Assert.Equal(NotificationType.CoAuthorLeft, notification.Type);
        }

        [Fact]
        public async Task Remove_OwnerCancelsPendingInvitation_WithdrawsTheInvitationNotification()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var playList = TestEntities.PlayList(owner.Id);
            var invitationNotification = TestEntities.Notification(
                invitee,
                owner,
                resourceKind: NotificationResourceKind.PlayList);
            invitationNotification.ResourceId = playList.Id;
            await SeedAsync(
                owner,
                invitee,
                playList,
                TestEntities.PlayListCoAuthor(playList, invitee, owner, CoAuthorStatus.Pending),
                invitationNotification);

            var result = await CreateRemoveHandler().Handle(
                new RemovePlayListCoAuthorCommand(owner.Id, playList.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(await Database.PlayListCoAuthors.AnyAsync(TestContext.Current.CancellationToken));
            Assert.False(await Database.Notifications.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Remove_CoAuthorRemovesAnotherCoAuthor_ReturnsForbidden()
        {
            var owner = TestEntities.User(1, "owner");
            var first = TestEntities.User(2, "first");
            var second = TestEntities.User(3, "second");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(
                owner,
                first,
                second,
                playList,
                TestEntities.PlayListCoAuthor(playList, first, owner),
                TestEntities.PlayListCoAuthor(playList, second, owner));

            var result = await CreateRemoveHandler().Handle(
                new RemovePlayListCoAuthorCommand(first.Id, playList.Id, second.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
        }

        [Fact]
        public async Task Remove_TheOwner_ReturnsNotFoundBecauseTheOwnerIsNeverStored()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, coAuthor, playList, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await CreateRemoveHandler().Handle(
                new RemovePlayListCoAuthorCommand(coAuthor.Id, playList.Id, owner.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task List_OwnerAndCoAuthorSeeEveryMember_StrangerIsForbidden()
        {
            var owner = TestEntities.User(1, "owner");
            var accepted = TestEntities.User(2, "accepted");
            var pending = TestEntities.User(3, "pending");
            var stranger = TestEntities.User(4, "stranger");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(
                owner,
                accepted,
                pending,
                stranger,
                playList,
                TestEntities.PlayListCoAuthor(playList, accepted, owner),
                TestEntities.PlayListCoAuthor(playList, pending, owner, CoAuthorStatus.Pending));

            var asOwner = await CreateListHandler().Handle(
                new GetPlayListCoAuthorsQuery(owner.Id, playList.Id),
                TestContext.Current.CancellationToken);
            var asCoAuthor = await CreateListHandler().Handle(
                new GetPlayListCoAuthorsQuery(accepted.Id, playList.Id),
                TestContext.Current.CancellationToken);
            var asStranger = await CreateListHandler().Handle(
                new GetPlayListCoAuthorsQuery(stranger.Id, playList.Id),
                TestContext.Current.CancellationToken);
            var asPending = await CreateListHandler().Handle(
                new GetPlayListCoAuthorsQuery(pending.Id, playList.Id),
                TestContext.Current.CancellationToken);

            Assert.Equal(2, asOwner.AssertSuccess<CoAuthorMembersApplicationResponse>().Items.Count);
            Assert.Equal(2, asCoAuthor.AssertSuccess<CoAuthorMembersApplicationResponse>().Items.Count);
            Assert.IsAssignableFrom<Forbidden>(asStranger.Value);
            Assert.IsAssignableFrom<Forbidden>(asPending.Value);
        }
    }
}
