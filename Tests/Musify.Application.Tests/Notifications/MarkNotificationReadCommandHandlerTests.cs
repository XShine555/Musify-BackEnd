using Musify.Application.Notifications;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Notifications
{
    public sealed class MarkNotificationReadCommandHandlerTests : HandlerTestBase
    {
        readonly TimeProvider _timeProvider = TestClock.Create();

        MarkNotificationReadCommandHandler CreateHandler() => new MarkNotificationReadCommandHandler(
            Database,
            _timeProvider,
            NoOpLogger<MarkNotificationReadCommandHandler>());

        [Fact]
        public async Task Handle_Recipient_SetsTheReadTimestamp()
        {
            var recipient = TestEntities.User(1, "recipient");
            var actor = TestEntities.User(2, "actor");
            var notification = TestEntities.Notification(recipient, actor);
            await SeedAsync(recipient, actor, notification);

            var result = await CreateHandler().Handle(
                new MarkNotificationReadCommand(recipient.Id, notification.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(TestClock.Now, notification.ReadAt);
        }

        [Fact]
        public async Task Handle_AlreadyRead_KeepsTheOriginalTimestamp()
        {
            var recipient = TestEntities.User(1, "recipient");
            var actor = TestEntities.User(2, "actor");
            var originalReadAt = TestClock.Now.AddDays(-1);
            var notification = TestEntities.Notification(recipient, actor, readAt: originalReadAt);
            await SeedAsync(recipient, actor, notification);

            var result = await CreateHandler().Handle(
                new MarkNotificationReadCommand(recipient.Id, notification.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(originalReadAt, notification.ReadAt);
        }

        [Fact]
        public async Task Handle_NotificationOfAnotherUser_ReturnsNotFoundAndLeavesItUnread()
        {
            var recipient = TestEntities.User(1, "recipient");
            var actor = TestEntities.User(2, "actor");
            var notification = TestEntities.Notification(recipient, actor);
            await SeedAsync(recipient, actor, notification);

            var result = await CreateHandler().Handle(
                new MarkNotificationReadCommand(actor.Id, notification.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
            Assert.Null(notification.ReadAt);
        }

        [Fact]
        public async Task Handle_NotificationMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(
                new MarkNotificationReadCommand(1, Guid.NewGuid()),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
