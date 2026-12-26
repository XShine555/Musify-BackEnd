using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Jobs;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Infrastructure.Tests.Jobs
{
    public sealed class PlayBackCleanupJobTests
    {
        const int RetentionDays = 5;

        static readonly DateTime _limit = TestClock.Now.AddDays(-RetentionDays);

        static readonly WorkerConfiguration _configuration = new WorkerConfiguration
        {
            PlayBackDeviceRetentionDays = RetentionDays,
            PlayBackReceiptRetentionDays = RetentionDays
        };

        static PlayBackDevice CreateDevice(string name, DateTime lastSeenAt) => new PlayBackDevice
        {
            UserId = 1,
            DeviceId = Guid.NewGuid(),
            Name = name,
            Type = PlayBackDeviceType.Web,
            ConnectedAt = lastSeenAt,
            LastSeenAt = lastSeenAt
        };

        static PlayBackCommandReceipt CreateReceipt(string id, DateTime createdAt) =>
            new PlayBackCommandReceipt { Id = id, FingerPrint = "fingerprint", CreatedAt = createdAt };

        [Fact]
        public async Task DeviceCleanup_RemovesOnlyTheDevicesNotSeenDuringTheRetention()
        {
            await using var database = await TestDatabase.CreateAsync();
            database.PlayBackDevices.AddRange(
                CreateDevice("Forgotten", _limit.AddSeconds(-1)),
                CreateDevice("At the limit", _limit),
                CreateDevice("In use", TestClock.Now));
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
            var job = new PlayBackDeviceCleanupJob(
                database, _configuration, NullLogger<PlayBackDeviceCleanupJob>.Instance, TestClock.Create());

            await job.RunAsync(TestContext.Current.CancellationToken);

            var remaining = await database.PlayBackDevices
                .Select(device => device.Name)
                .OrderBy(name => name)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(["At the limit", "In use"], remaining);
        }

        [Fact]
        public async Task ReceiptCleanup_RemovesOnlyTheReceiptsPastTheRetention()
        {
            await using var database = await TestDatabase.CreateAsync();
            database.PlayBackCommandReceipts.AddRange(
                CreateReceipt("1:old", _limit.AddSeconds(-1)),
                CreateReceipt("2:at-the-limit", _limit),
                CreateReceipt("3:recent", TestClock.Now));
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
            var job = new PlayBackReceiptCleanupJob(
                database, _configuration, NullLogger<PlayBackReceiptCleanupJob>.Instance, TestClock.Create());

            await job.RunAsync(TestContext.Current.CancellationToken);

            var remaining = await database.PlayBackCommandReceipts
                .Select(receipt => receipt.Id)
                .OrderBy(id => id)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(["2:at-the-limit", "3:recent"], remaining);
        }
    }
}
