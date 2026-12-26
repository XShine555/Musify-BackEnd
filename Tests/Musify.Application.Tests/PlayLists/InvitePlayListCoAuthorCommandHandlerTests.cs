using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Notifications.Services;
using Musify.Application.PlayLists;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class InvitePlayListCoAuthorCommandHandlerTests : HandlerTestBase
    {
        InvitePlayListCoAuthorCommandHandler CreateHandler() => CreateHandler(TestConfigurations.CoAuthor());

        InvitePlayListCoAuthorCommandHandler CreateHandler(CoAuthorConfiguration configuration) =>
            new InvitePlayListCoAuthorCommandHandler(
                Database,
                new NotificationPublisher(Database, TestClock.Create()),
                configuration,
                TestClock.Create(),
                NoOpLogger<InvitePlayListCoAuthorCommandHandler>());

        [Fact]
        public async Task Handle_Owner_CreatesAPendingInvitationAndNotifiesTheInvitee()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var playList = TestEntities.PlayList(owner.Id, "Road Trip");
            await SeedAsync(owner, invitee, playList);

            var result = await CreateHandler().Handle(
                new InvitePlayListCoAuthorCommand(owner.Id, playList.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<CoAuthorMemberApplicationResponse>();
            Assert.Equal(invitee.Id, response.UserId);
            Assert.Equal(CoAuthorStatus.Pending, response.Status);

            var notification = await Database.Notifications.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(invitee.Id, notification.RecipientUserId);
            Assert.Equal(owner.Id, notification.ActorUserId);
            Assert.Equal(NotificationType.CoAuthorInvitationReceived, notification.Type);
            Assert.Equal(NotificationResourceKind.PlayList, notification.ResourceKind);
            Assert.Equal(playList.Id, notification.ResourceId);
            Assert.Equal("Road Trip", notification.ResourceName);
        }

        [Fact]
        public async Task Handle_PlayListMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(
                new InvitePlayListCoAuthorCommand(1, Guid.NewGuid(), 2),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_AcceptedCoAuthor_CannotInviteOthers()
        {
            var owner = TestEntities.User(1, "owner");
            var coAuthor = TestEntities.User(2, "co-author");
            var invitee = TestEntities.User(3, "invitee");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, coAuthor, invitee, playList, TestEntities.PlayListCoAuthor(playList, coAuthor, owner));

            var result = await CreateHandler().Handle(
                new InvitePlayListCoAuthorCommand(coAuthor.Id, playList.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
        }

        [Fact]
        public async Task Handle_InvitingTheOwner_ReturnsValidationFailed()
        {
            var owner = TestEntities.User(1, "owner");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(
                new InvitePlayListCoAuthorCommand(owner.Id, playList.Id, owner.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task Handle_UnknownUser_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(
                new InvitePlayListCoAuthorCommand(owner.Id, playList.Id, 99),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Theory]
        [InlineData(CoAuthorStatus.Pending)]
        [InlineData(CoAuthorStatus.Accepted)]
        public async Task Handle_AlreadyInvitedOrCoAuthor_ReturnsConflict(CoAuthorStatus status)
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, invitee, playList, TestEntities.PlayListCoAuthor(playList, invitee, owner, status));

            var result = await CreateHandler().Handle(
                new InvitePlayListCoAuthorCommand(owner.Id, playList.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
        }

        [Fact]
        public async Task Handle_LimitReachedCountingPendingInvitations_ReturnsConflict()
        {
            var owner = TestEntities.User(1, "owner");
            var accepted = TestEntities.User(2, "accepted");
            var pending = TestEntities.User(3, "pending");
            var extra = TestEntities.User(4, "extra");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(
                owner,
                accepted,
                pending,
                extra,
                playList,
                TestEntities.PlayListCoAuthor(playList, accepted, owner),
                TestEntities.PlayListCoAuthor(playList, pending, owner, CoAuthorStatus.Pending));

            var result = await CreateHandler(TestConfigurations.CoAuthor(maximumPerResource: 2)).Handle(
                new InvitePlayListCoAuthorCommand(owner.Id, playList.Id, extra.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
        }

        [Fact]
        public async Task Handle_InvitedConcurrently_ReturnsConflictAndNotifiesOnce()
        {
            var owner = TestEntities.User(1, "owner");
            var invitee = TestEntities.User(2, "invitee");
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, invitee, playList);
            StoreBeforeNextSave(TestEntities.PlayListCoAuthor(playList, invitee, owner, CoAuthorStatus.Pending));

            var result = await CreateHandler().Handle(
                new InvitePlayListCoAuthorCommand(owner.Id, playList.Id, invitee.Id),
                TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
            Assert.Single(await StoredData.PlayListCoAuthors.ToListAsync(TestContext.Current.CancellationToken));
            Assert.Empty(await StoredData.Notifications.ToListAsync(TestContext.Current.CancellationToken));
        }
    }
}
