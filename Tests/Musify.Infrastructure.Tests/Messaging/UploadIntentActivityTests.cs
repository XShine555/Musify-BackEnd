using MassTransit;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Activities.UploadIntents;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Logs;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class UploadIntentActivityTests
    {
        [Fact]
        public async Task Consumption_LogsAllIntentsAndCompensationIsRepeatable()
        {
            await using var database = await TestDatabase.CreateAsync();
            var user = TestEntities.User();
            database.Users.Add(user);
            var issued = CreateIntent(user.Id);
            var consumed = CreateIntent(user.Id);
            consumed.Status = UploadIntentStatus.Consumed;
            database.UploadIntents.AddRange(issued, consumed);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var context = Substitute.For<ExecuteContext<ConsumeUploadIntentsArguments>>();
            context.Arguments.Returns(new ConsumeUploadIntentsArguments([issued.Id, consumed.Id, issued.Id]));
            context.CancellationToken.Returns(TestContext.Current.CancellationToken);
            var activity = new ConsumeUploadIntentsActivity(database, NullLogger<ConsumeUploadIntentsActivity>.Instance, TestClock.Create());

            await activity.Execute(context);

            Assert.Equal(UploadIntentStatus.Consumed, issued.Status);
            context.Received(1).Completed(Arg.Is<ConsumeUploadIntentsLog>(log =>
                log.IntentIds.Length == 2 && log.IntentIds.Contains(issued.Id) && log.IntentIds.Contains(consumed.Id)));

            var compensation = Substitute.For<CompensateContext<ConsumeUploadIntentsLog>>();
            compensation.Log.Returns(new ConsumeUploadIntentsLog([issued.Id]));
            compensation.CancellationToken.Returns(TestContext.Current.CancellationToken);
            await activity.Compensate(compensation);
            await activity.Compensate(compensation);

            Assert.Equal(UploadIntentStatus.Issued, issued.Status);
            Assert.Equal(UploadIntentStatus.Consumed, consumed.Status);
        }

        [Fact]
        public async Task MissingIntent_DoesNotConsumeTheRemainingIntents()
        {
            await using var database = await TestDatabase.CreateAsync();
            var user = TestEntities.User();
            database.Users.Add(user);
            var intent = CreateIntent(user.Id);
            database.UploadIntents.Add(intent);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var context = Substitute.For<ExecuteContext<ConsumeUploadIntentsArguments>>();
            context.Arguments.Returns(new ConsumeUploadIntentsArguments([intent.Id, Guid.NewGuid()]));
            var activity = new ConsumeUploadIntentsActivity(database, NullLogger<ConsumeUploadIntentsActivity>.Instance, TestClock.Create());

            await Assert.ThrowsAsync<InvalidOperationException>(() => activity.Execute(context));

            Assert.Equal(UploadIntentStatus.Issued, intent.Status);
        }

        [Fact]
        public async Task Compensation_ExpiredIntentRemainsExpired()
        {
            await using var database = await TestDatabase.CreateAsync();
            var user = TestEntities.User();
            database.Users.Add(user);
            var intent = CreateIntent(user.Id);
            intent.Status = UploadIntentStatus.Consumed;
            intent.ExpiresAt = TestClock.Now.AddMinutes(-1);
            database.UploadIntents.Add(intent);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var context = Substitute.For<CompensateContext<ConsumeUploadIntentsLog>>();
            context.Log.Returns(new ConsumeUploadIntentsLog([intent.Id]));
            var activity = new ConsumeUploadIntentsActivity(database, NullLogger<ConsumeUploadIntentsActivity>.Instance, TestClock.Create());

            await activity.Compensate(context);

            Assert.Equal(UploadIntentStatus.Expired, intent.Status);
        }

        static UploadIntent CreateIntent(long userId)
        {
            return new UploadIntent
            {
                CreatedAt = TestClock.Now,
                UserId = userId,
                Bucket = "bucket",
                Key = Guid.NewGuid().ToString(),
                ObjectName = "picture.webp",
                ContentType = "image/webp",
                Purpose = UploadIntentPurpose.TrackPicture,
                ExpiresAt = TestClock.Now.AddHours(1)
            };
        }
    }
}
