using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Albums;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class CreateAlbumCancellationTests
    {
        [Fact]
        public async Task CancellationDuringPublication_PropagatesWithoutSavingTheAlbum()
        {
            await using var database = await TestDatabase.CreateAsync();
            var user = TestEntities.User();
            database.Users.Add(user);
            var intent = new UploadIntent
            {
                CreatedAt = TestClock.Now,
                UserId = user.Id,
                Bucket = "bucket",
                Key = "source.png",
                ObjectName = "source.png",
                ContentType = "image/png",
                Purpose = UploadIntentPurpose.AlbumPicture,
                ExpiresAt = TestClock.Now.AddHours(1)
            };
            database.UploadIntents.Add(intent);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var storage = Substitute.For<IStorageService>();
            storage.HeadObjectAsync(intent.Bucket, intent.Key, Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/png", 100));
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            var eventBus = Substitute.For<IEventBus>();
            eventBus.PublishAsync(Arg.Any<CreateAlbumResourcesEvent>(), Arg.Any<CancellationToken>())
                .Returns(async _ =>
                {
                    await cancellation.CancelAsync();
                    cancellation.Token.ThrowIfCancellationRequested();
                });
            var handler = new CreateAlbumCommandHandler(eventBus, database,
                new UploadIntentValidator(database, storage, TestClock.Create()), NullLogger<CreateAlbumCommandHandler>.Instance,
                new ApplicationStorageConfiguration { Bucket = "bucket" }, new AlbumConfiguration(),
                new UploadIntentConfiguration());

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.Handle(
                new CreateAlbumCommand(user.Id, "Album", null, 2026, intent.Id), cancellation.Token).AsTask());

            Assert.False(await database.Albums.AnyAsync(TestContext.Current.CancellationToken));
        }
    }
}
