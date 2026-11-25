using Microsoft.EntityFrameworkCore;
using Musify.Application.Notifications;
using Musify.Application.Tests.TestSupport;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Notifications
{
    public sealed class MarkAllNotificationsReadCommandHandlerTests : HandlerTestBase
    {
        MarkAllNotificationsReadCommandHandler CreateHandler() => new MarkAllNotificationsReadCommandHandler(
            Database,
            TestClock.Create(),
            NoOpLogger<MarkAllNotificationsReadCommandHandler>());

        [Fact]
        public async Task Handle_MarksEveryUnreadNotificationOfTheUserAndNoOneElsesOrAlreadyRead()
        {
            var recipient = TestEntities.User(1, "recipient");
            var other = TestEntities.User(2, "other");
            var alreadyRead = TestClock.Now.AddDays(-1);
            await SeedAsync(
                recipient,
                other,
                TestEntities.Notification(recipient, other, resourceName: "Unread"),
                TestEntities.Notification(recipient, other, resourceName: "Read", readAt: alreadyRead),
                TestEntities.Notification(other, recipient, resourceName: "Foreign"));

            var result = await CreateHandler().Handle(
                new MarkAllNotificationsReadCommand(recipient.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Database.ChangeTracker.Clear();
            var stored = await Database.Notifications.ToDictionaryAsync(
                notification => notification.ResourceName,
                TestContext.Current.CancellationToken);
            Assert.Equal(TestClock.Now, stored["Unread"].ReadAt);
            Assert.Equal(alreadyRead, stored["Read"].ReadAt);
            Assert.Null(stored["Foreign"].ReadAt);
        }
    }
}
