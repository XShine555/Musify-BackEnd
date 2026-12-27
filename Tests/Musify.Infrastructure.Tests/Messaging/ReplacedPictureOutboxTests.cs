using MassTransit;
using MassTransit.Courier.Contracts;
using MassTransit.EntityFrameworkCoreIntegration;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Activities.Pictures;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Logs;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    /// <summary>
    /// Uses the outbox without its delivery, which leaves the state of a worker that stops right after saving the change.
    /// </summary>
    public sealed class ReplacedPictureOutboxTests
    {
        const string NewOriginalKey = "uploads/1/Pictures/new-original.webp";

        CancellationToken Token => TestContext.Current.CancellationToken;

        static ServiceProvider BuildServices(TestDatabase database)
        {
            var services = new ServiceCollection();
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            services.AddSingleton(database);
            services.AddSingleton<IDatabase>(database);
            services.AddMassTransitTestHarness(registration =>
            {
                registration.SetKebabCaseEndpointNameFormatter();
                registration.AddEntityFrameworkOutbox<TestDatabase>(outbox =>
                {
                    outbox.UseSqlite();
                    outbox.UseBusOutbox(busOutbox => busOutbox.DisableDeliveryService());
                });
                registration.AddActivity<ChangeTrackPictureActivity, ChangeTrackPictureArguments, ChangeTrackPictureLog>();
                registration.AddActivity<ChangeAlbumPictureActivity, ChangeAlbumPictureArguments, ChangeAlbumPictureLog>();
                registration.AddActivity<ChangePlayListPictureActivity, ChangePlayListPictureArguments, ChangePlayListPictureLog>();
            });

            return services.BuildServiceProvider(validateScopes: true);
        }

        [Theory]
        [InlineData(UploadIntentPurpose.TrackPicture)]
        [InlineData(UploadIntentPurpose.AlbumPicture)]
        [InlineData(UploadIntentPurpose.PlayListPicture)]
        public async Task ChangedPicture_IsSavedTogetherWithTheRequestToDeleteThePreviousOne(UploadIntentPurpose purpose)
        {
            await using var database = await TestDatabase.CreateAsync();
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            var album = TestEntities.Album(owner.Id);
            var playList = TestEntities.PlayList(owner.Id);
            database.AddRange(owner, track, album, playList);
            await database.SaveChangesAsync(Token);
            database.ChangeTracker.Clear();
            await using var services = BuildServices(database);
            var harness = services.GetRequiredService<ITestHarness>();
            harness.TestTimeout = TimeSpan.FromSeconds(10);
            await harness.Start();

            await ExecuteAsync(harness, purpose switch
            {
                UploadIntentPurpose.TrackPicture => new ChangeTrackPictureArguments(track.Id, NewOriginalKey, "small", "medium", "large"),
                UploadIntentPurpose.AlbumPicture => new ChangeAlbumPictureArguments(album.Id, NewOriginalKey, "small", "medium", "large"),
                UploadIntentPurpose.PlayListPicture => new ChangePlayListPictureArguments(playList.Id, NewOriginalKey, "small", "medium", "large"),
                _ => throw new ArgumentOutOfRangeException(nameof(purpose))
            });

            database.ChangeTracker.Clear();
            var savedTypes = await database.Set<OutboxMessage>().Select(message => message.MessageType).ToListAsync(Token);
            Assert.Equal(2, savedTypes.Count);
            Assert.Single(savedTypes, type => type.Contains(nameof(DeletePicturesEvent), StringComparison.Ordinal));
        }

        async Task ExecuteAsync(ITestHarness harness, object arguments)
        {
            var endpointName = arguments switch
            {
                ChangeTrackPictureArguments => ChangeTrackPictureActivity.ExecuteEndpointName,
                ChangeAlbumPictureArguments => ChangeAlbumPictureActivity.ExecuteEndpointName,
                _ => ChangePlayListPictureActivity.ExecuteEndpointName
            };
            var builder = new RoutingSlipBuilder(NewId.NextGuid());
            builder.AddVariable("small", "new-small.webp");
            builder.AddVariable("medium", "new-medium.webp");
            builder.AddVariable("large", "new-large.webp");
            builder.AddActivity("Activity", new Uri($"queue:{endpointName}_execute"), arguments);
            await harness.Bus.Execute(builder.Build());

            Assert.True(await harness.Published.Any<RoutingSlipCompleted>(Token));
        }
    }
}
