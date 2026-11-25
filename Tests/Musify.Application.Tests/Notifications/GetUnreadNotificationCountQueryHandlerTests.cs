using Musify.Application.Notifications;
using Musify.Application.Notifications.Responses;
using Musify.Application.Tests.TestSupport;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Notifications
{
    public sealed class GetUnreadNotificationCountQueryHandlerTests : HandlerTestBase
    {
        GetUnreadNotificationCountQueryHandler CreateHandler() => new GetUnreadNotificationCountQueryHandler(Database);

        [Fact]
        public async Task Handle_CountsOnlyTheUnreadNotificationsOfTheUser()
        {
            var recipient = TestEntities.User(1, "recipient");
            var actor = TestEntities.User(2, "actor");
            await SeedAsync(
                recipient,
                actor,
                TestEntities.Notification(recipient, actor),
                TestEntities.Notification(recipient, actor),
                TestEntities.Notification(recipient, actor, readAt: TestClock.Now),
                TestEntities.Notification(actor, recipient));

            var result = await CreateHandler().Handle(
                new GetUnreadNotificationCountQuery(recipient.Id),
                TestContext.Current.CancellationToken);

            Assert.Equal(2, result.AssertSuccess<UnreadNotificationCountApplicationResponse>().Count);
        }

        [Fact]
        public async Task Handle_NoNotifications_ReturnsZero()
        {
            var result = await CreateHandler().Handle(
                new GetUnreadNotificationCountQuery(1),
                TestContext.Current.CancellationToken);

            Assert.Equal(0, result.AssertSuccess<UnreadNotificationCountApplicationResponse>().Count);
        }
    }
}
