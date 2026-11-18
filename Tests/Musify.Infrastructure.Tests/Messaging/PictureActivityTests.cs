using MassTransit;
using MassTransit.Courier.Contracts;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit;
using Musify.Infrastructure.MassTransit.Activities.Pictures;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Logs;
using Musify.Infrastructure.MassTransit.RoutingSlip;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class PictureActivityTests
    {
        [Theory]
        [InlineData(ProcessingWorkflowKind.TrackPicture)]
        [InlineData(ProcessingWorkflowKind.AlbumPicture)]
        [InlineData(ProcessingWorkflowKind.PlayListPicture)]
        public async Task LaterFailure_CompensatesPersistedPictureNames(ProcessingWorkflowKind kind)
        {
            await using var database = await TestDatabase.CreateAsync();
            var user = TestEntities.User();
            database.Users.Add(user);

            var track = TestEntities.Track(user);
            var album = TestEntities.Album(user.Id);
            var playList = TestEntities.PlayList(user.Id);
            database.Tracks.Add(track);
            database.Albums.Add(album);
            database.PlayLists.Add(playList);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var services = new ServiceCollection();
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            services.AddSingleton<IDatabase>(database);
            services.AddMassTransitTestHarness(registration =>
            {
                registration.SetKebabCaseEndpointNameFormatter();
                registration.AddActivity<ChangeTrackPictureActivity, ChangeTrackPictureArguments, ChangeTrackPictureLog>();
                registration.AddActivity<ChangeAlbumPictureActivity, ChangeAlbumPictureArguments, ChangeAlbumPictureLog>();
                registration.AddActivity<ChangePlayListPictureActivity, ChangePlayListPictureArguments, ChangePlayListPictureLog>();
                registration.AddExecuteActivity<FailAfterChangeActivity, MarkTrackAsFailedArguments>();
            });

            await using var provider = services.BuildServiceProvider(validateScopes: true);
            var harness = provider.GetRequiredService<ITestHarness>();
            harness.TestTimeout = TimeSpan.FromSeconds(10);
            await harness.Start();

            var builder = new RoutingSlipBuilder(NewId.NextGuid());
            builder.AddVariable("small", "new-small.webp");
            builder.AddVariable("medium", "new-medium.webp");
            builder.AddVariable("large", "new-large.webp");

            switch (kind)
            {
                case ProcessingWorkflowKind.TrackPicture:
                    builder.AddActivity("ChangePicture", new Uri("queue:change-track-picture_execute"),
                        new ChangeTrackPictureArguments(track.Id, "new-original.webp", "small", "medium", "large"));
                    break;
                case ProcessingWorkflowKind.AlbumPicture:
                    builder.AddActivity("ChangePicture", new Uri("queue:change-album-picture_execute"),
                        new ChangeAlbumPictureArguments(album.Id, "new-original.webp", "small", "medium", "large"));
                    break;
                case ProcessingWorkflowKind.PlayListPicture:
                    builder.AddActivity("ChangePicture", new Uri("queue:change-play-list-picture_execute"),
                        new ChangePlayListPictureArguments(playList.Id, "new-original.webp", "small", "medium", "large"));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }

            builder.AddActivity("FailAfterChange", new Uri("queue:fail-after-change_execute"), new MarkTrackAsFailedArguments(track.Id));
            var slip = builder.Build();
            await harness.Bus.Execute(slip);

            Assert.True(await harness.Published.Any<RoutingSlipFaulted>(message =>
                message.Context.Message.TrackingNumber == slip.TrackingNumber, cancellationToken: TestContext.Current.CancellationToken));

            database.ChangeTracker.Clear();

            switch (kind)
            {
                case ProcessingWorkflowKind.TrackPicture:
                    var restoredTrack = await database.Tracks.FindAsync([track.Id], TestContext.Current.CancellationToken);
                    Assert.NotNull(restoredTrack);
                    Assert.Equal("original.webp", restoredTrack.Pictures.OriginalName);
                    Assert.Equal("small.webp", restoredTrack.Pictures.SmallName);
                    Assert.Equal(ProcessingStatus.Completed, restoredTrack.Pictures.ProcessingStatus);
                    break;
                case ProcessingWorkflowKind.AlbumPicture:
                    var restoredAlbum = await database.Albums.FindAsync([album.Id], TestContext.Current.CancellationToken);
                    Assert.NotNull(restoredAlbum);
                    Assert.NotNull(restoredAlbum.Pictures);
                    Assert.Equal("original.webp", restoredAlbum.Pictures.OriginalName);
                    Assert.Equal("small.webp", restoredAlbum.Pictures.SmallName);
                    break;
                case ProcessingWorkflowKind.PlayListPicture:
                    var restoredPlayList = await database.PlayLists.FindAsync([playList.Id], TestContext.Current.CancellationToken);
                    Assert.NotNull(restoredPlayList);
                    Assert.NotNull(restoredPlayList.Pictures);
                    Assert.Equal("original.webp", restoredPlayList.Pictures.OriginalName);
                    Assert.Equal("small.webp", restoredPlayList.Pictures.SmallName);
                    break;
            }
        }

        // This activity exists only to force compensation in the enclosing workflow test.
        public sealed class FailAfterChangeActivity : IExecuteActivity<MarkTrackAsFailedArguments>
        {
            public Task<ExecutionResult> Execute(ExecuteContext<MarkTrackAsFailedArguments> context)
            {
                throw new InvalidOperationException("Failure after the picture change.");
            }
        }
    }
}
