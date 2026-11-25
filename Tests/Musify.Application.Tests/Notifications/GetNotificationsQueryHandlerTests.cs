using Musify.Application.Notifications;
using Musify.Application.Notifications.Responses;
using Musify.Application.Shared;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Notifications
{
    public sealed class GetNotificationsQueryHandlerTests : HandlerTestBase
    {
        GetNotificationsQueryHandler CreateHandler() => new GetNotificationsQueryHandler(Database);

        [Fact]
        public async Task Handle_ReturnsOnlyTheRecipientNotificationsNewestFirstWithTheActorName()
        {
            var recipient = TestEntities.User(1, "recipient");
            var actor = TestEntities.User(2, "actor");
            var older = TestEntities.Notification(recipient, actor, resourceName: "Older", createdAt: TestClock.Now.AddHours(-2));
            var newer = TestEntities.Notification(recipient, actor, resourceName: "Newer", createdAt: TestClock.Now);
            var foreign = TestEntities.Notification(actor, recipient, resourceName: "Foreign");
            await SeedAsync(recipient, actor, older, newer, foreign);

            var result = await CreateHandler().Handle(
                new GetNotificationsQuery(recipient.Id, UnreadOnly: false, PageNumber: 1, PageSize: 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<NotificationApplicationResponse>>();
            Assert.Equal(["Newer", "Older"], page.Items.Select(item => item.ResourceName));
            Assert.All(page.Items, item => Assert.Equal("actor", item.ActorName));
            Assert.Equal(2, page.TotalItemCount);
        }

        [Fact]
        public async Task Handle_UnreadOnly_SkipsNotificationsAlreadyRead()
        {
            var recipient = TestEntities.User(1, "recipient");
            var actor = TestEntities.User(2, "actor");
            var unread = TestEntities.Notification(recipient, actor, resourceName: "Unread");
            var read = TestEntities.Notification(recipient, actor, resourceName: "Read", readAt: TestClock.Now);
            await SeedAsync(recipient, actor, unread, read);

            var result = await CreateHandler().Handle(
                new GetNotificationsQuery(recipient.Id, UnreadOnly: true, PageNumber: 1, PageSize: 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<NotificationApplicationResponse>>();
            Assert.Equal("Unread", Assert.Single(page.Items).ResourceName);
        }

        [Fact]
        public async Task Handle_PagesTheResults()
        {
            var recipient = TestEntities.User(1, "recipient");
            var actor = TestEntities.User(2, "actor");
            await SeedAsync(
                recipient,
                actor,
                TestEntities.Notification(recipient, actor, resourceName: "First", createdAt: TestClock.Now.AddHours(-3)),
                TestEntities.Notification(recipient, actor, resourceName: "Second", createdAt: TestClock.Now.AddHours(-2)),
                TestEntities.Notification(recipient, actor, resourceName: "Third", createdAt: TestClock.Now.AddHours(-1)));

            var result = await CreateHandler().Handle(
                new GetNotificationsQuery(recipient.Id, UnreadOnly: false, PageNumber: 2, PageSize: 2),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<NotificationApplicationResponse>>();
            Assert.Equal("First", Assert.Single(page.Items).ResourceName);
            Assert.Equal(3, page.TotalItemCount);
        }

        [Fact]
        public async Task Handle_NotificationOfAnotherUser_IsNeverReturned()
        {
            var recipient = TestEntities.User(1, "recipient");
            var other = TestEntities.User(2, "other");
            await SeedAsync(recipient, other, TestEntities.Notification(recipient, other));

            var result = await CreateHandler().Handle(
                new GetNotificationsQuery(other.Id, UnreadOnly: false, PageNumber: 1, PageSize: 10),
                TestContext.Current.CancellationToken);

            Assert.Empty(result.AssertSuccess<PaginatedResponse<NotificationApplicationResponse>>().Items);
        }
    }
}
