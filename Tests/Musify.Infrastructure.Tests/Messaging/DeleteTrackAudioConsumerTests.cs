using MassTransit;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Consumers;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class DeleteTrackAudioConsumerTests
    {
        const string Bucket = "bucket";

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task ConsumeAsync(TestDatabase database, string folderName)
        {
            var context = Substitute.For<ConsumeContext<DeleteTrackAudioEvent>>();
            context.Message.Returns(new DeleteTrackAudioEvent(folderName));
            context.CancellationToken.Returns(Token);

            await new DeleteTrackAudioConsumer(
                    database,
                    _storageService,
                    new ApplicationStorageConfiguration { Bucket = Bucket },
                    new TrackConfiguration(),
                    NullLogger<DeleteTrackAudioConsumer>.Instance)
                .Consume(context);
        }

        [Fact]
        public async Task UnusedFolder_IsDeleted()
        {
            await using var database = await TestDatabase.CreateAsync();

            await ConsumeAsync(database, "unused");

            await _storageService.Received(1).RemoveFolderAsync(Bucket, "Tracks/ProcessedAudios/unused", Token);
        }

        [Fact]
        public async Task FolderThatATrackUses_IsKept()
        {
            await using var database = await TestDatabase.CreateAsync();
            var owner = TestEntities.User();
            database.AddRange(owner, TestEntities.Track(owner, audio: new TrackAudio
            {
                FolderName = "used",
                TranscodeStatus = ProcessingStatus.Completed
            }));
            await database.SaveChangesAsync(Token);

            await ConsumeAsync(database, "used");

            Assert.Empty(_storageService.ReceivedCalls());
        }

        [Fact]
        public async Task EmptyName_NeverReachesTheFolderOfEveryTrack()
        {
            await using var database = await TestDatabase.CreateAsync();

            await Assert.ThrowsAsync<ArgumentException>(() => ConsumeAsync(database, " "));

            Assert.Empty(_storageService.ReceivedCalls());
        }
    }
}
