using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Jobs;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class UploadIntentExpirationTests
    {
        [Fact]
        public async Task ExpirationAndRetention_OnlyChangeEligibleRows()
        {
            await using var database = await TestDatabase.CreateAsync();
            var user = TestEntities.User();
            database.Users.Add(user);
            var expired = CreateIntent(user.Id, UploadIntentStatus.Issued, TestClock.Now.AddHours(-1));
            var active = CreateIntent(user.Id, UploadIntentStatus.Issued, TestClock.Now.AddHours(1));
            var consumed = CreateIntent(user.Id, UploadIntentStatus.Consumed, TestClock.Now.AddDays(-3));
            var oldExpired = CreateIntent(user.Id, UploadIntentStatus.Expired, TestClock.Now.AddDays(-3));
            database.UploadIntents.AddRange(expired, active, consumed, oldExpired);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var services = new ServiceCollection();
            services.AddSingleton<IDatabase>(database);
            await using var provider = services.BuildServiceProvider();
            var job = new UploadIntentExpirationJob(provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<UploadIntentExpirationJob>.Instance,
                new UploadIntentConfiguration { ExpiredIntentsRetentionDays = 1 },
                TestClock.Create());

            await job.RunAsync(TestContext.Current.CancellationToken);

            database.ChangeTracker.Clear();
            var remaining = await database.UploadIntents.ToDictionaryAsync(intent => intent.Id, TestContext.Current.CancellationToken);
            Assert.Equal(UploadIntentStatus.Expired, remaining[expired.Id].Status);
            Assert.Equal(UploadIntentStatus.Issued, remaining[active.Id].Status);
            Assert.Equal(UploadIntentStatus.Consumed, remaining[consumed.Id].Status);
            Assert.False(remaining.ContainsKey(oldExpired.Id));
        }

        static UploadIntent CreateIntent(long userId, UploadIntentStatus status, DateTime expiresAt)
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
                Status = status,
                ExpiresAt = expiresAt
            };
        }
    }
}
