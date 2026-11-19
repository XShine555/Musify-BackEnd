using MassTransit;
using MassTransit.Courier.Contracts;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit.Activities.Audio;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Consumers;
using Musify.Infrastructure.MassTransit.Logs;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class AudioWorkflowTests
    {
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Workflow_PersistsTheOutcomeAndCleansTemporaryFiles(bool failTranscoding)
        {
            await using var database = await TestDatabase.CreateAsync();
            var user = TestEntities.User();
            var track = TestEntities.Track(user, audio: TestEntities.PendingAudio());
            database.Users.Add(user);
            database.Tracks.Add(track);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(directory);
            var configuration = new WorkerConfiguration { Routes = new WorkerRoutes { TemporaryFilesDirectory = directory } };
            var storage = Substitute.For<IStorageService>();
            storage.GetFileAsync("bucket", "original.mp3", Arg.Any<CancellationToken>())
                .Returns(_ => new MemoryStream("source-audio"u8.ToArray()));
            storage.TransferFilesAsync(Arg.Any<string>(), "bucket", "processed/final-folder", Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    var outputDirectory = call.ArgAt<string>(0);
                    Assert.Equal("transcoded", Path.GetFileName(outputDirectory));
                    Assert.Single(Directory.GetFiles(outputDirectory));
                    Assert.Equal("audio.m4a", Path.GetFileName(Directory.GetFiles(outputDirectory)[0]));
                    return Task.FromResult<IReadOnlyList<string>>(["processed/final-folder/audio.m4a"]);
                } );

            var transcoder = Substitute.For<IAudioTranscoderService>();
            transcoder.TranscodeToAudioFileAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(async call =>
                {
                    var outputDirectory = call.ArgAt<string>(1);
                    Directory.CreateDirectory(outputDirectory);
                    await File.WriteAllTextAsync(Path.Combine(outputDirectory, "audio.m4a"), "encoded-audio", call.ArgAt<CancellationToken>(2));
                    return new AudioTranscodeResult(failTranscoding ? 1 : 0, TimeSpan.FromSeconds(123.456));
                } );

            var services = new ServiceCollection();
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            services.AddSingleton<IDatabase>(database);
            services.AddSingleton(configuration);
            services.AddSingleton(storage);
            services.AddSingleton(transcoder);
            services.AddMassTransitTestHarness(registration =>
            {
                registration.SetKebabCaseEndpointNameFormatter();
                registration.AddConsumer<RoutingSlipCleanUpConsumer>();
                registration.AddConsumer<ProcessingSlipFaultConsumer>();
                registration.AddExecuteActivity<GenerateAudioWorkflowPathsActivity, GenerateAudioWorkflowPathsArguments>();
                registration.AddActivity<DownloadFileFromBucketActivity, DownloadFileFromBucketArguments, DownloadFileFromBucketLog>();
                registration.AddActivity<TranscodeAudioActivity, TranscodeAudioArguments, TranscodeAudioLog>();
                registration.AddActivity<TransferFilesToBucketActivity, TransferFilesToBucketArguments, TransferFilesToBucketLog>();
                registration.AddActivity<ChangeTrackAudioActivity, ChangeTrackAudioArguments, ChangeTrackAudioLog>();
            } );

            try
            {
                await using var provider = services.BuildServiceProvider(validateScopes: true);
                var harness = provider.GetRequiredService<ITestHarness>();
                harness.TestTimeout = TimeSpan.FromSeconds(10);
                await harness.Start();

                var slip = new AudioWorkflowRoutingSlipBuilder(configuration).Build(
                    new ChangeTrackAudioEvent(track.Id, "bucket", "original.mp3", "bucket", "processed/final-folder"),
                    correlationId: null).Build();
                await harness.Bus.Execute(slip, TestContext.Current.CancellationToken);

                if (failTranscoding)
                {
                    Assert.True(await harness.Published.Any<TrackAudioProcessingFailed>(
                        cancellationToken: TestContext.Current.CancellationToken));
                    Assert.True(await harness.Consumed.Any<RoutingSlipFaulted>(
                        cancellationToken: TestContext.Current.CancellationToken));
                }
                else
                {
                    Assert.True(await harness.Published.Any<TrackAudioProcessed>(
                        cancellationToken: TestContext.Current.CancellationToken));
                    Assert.True(await harness.Consumed.Any<RoutingSlipCompleted>(
                        cancellationToken: TestContext.Current.CancellationToken));
                }

                var stored = await database.Tracks.AsNoTracking().SingleAsync(entity => entity.Id == track.Id,
                    TestContext.Current.CancellationToken);
                Assert.Equal(failTranscoding ? ProcessingStatus.Failed : ProcessingStatus.Completed, stored.Audio.TranscodeStatus);
                Assert.Equal(ProcessingStatus.Completed, stored.Pictures.ProcessingStatus);

                if (!failTranscoding)
                {
                    Assert.Equal("final-folder", stored.Audio.FolderName);
                    Assert.Equal(123.456, stored.DurationSeconds);
                }

                Assert.Empty(Directory.GetDirectories(directory));
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
