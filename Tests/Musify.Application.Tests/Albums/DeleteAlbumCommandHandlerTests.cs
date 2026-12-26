using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class DeleteAlbumCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        DeleteAlbumCommandHandler CreateHandler() => new DeleteAlbumCommandHandler(Database, _eventBus, NoOpLogger<DeleteAlbumCommandHandler>());

        [Fact]
        public async Task Handle_Owner_RemovesAlbumAndRequestsTheDeletionOfItsPictures()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            Assert.NotNull(album.Pictures);
            album.Pictures.OriginalKey = "uploads/7/Albums/OriginalPictures/original.webp";
            await SeedAsync(owner, album);

            var result = await CreateHandler().Handle(new DeleteAlbumCommand(owner.Id, album.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Empty(await StoredData.Albums.ToListAsync(TestContext.Current.CancellationToken));
            await _eventBus.Received(1).PublishAsync(
                new DeletePicturesEvent(
                    UploadIntentPurpose.AlbumPicture,
                    owner.Id,
                    "uploads/7/Albums/OriginalPictures/original.webp",
                    "original.webp",
                    "small.webp",
                    "medium.webp",
                    "large.webp"),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_AlbumMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new DeleteAlbumCommand(1, Guid.NewGuid()), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndKeepsAlbum()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, stranger, album);

            var result = await CreateHandler().Handle(new DeleteAlbumCommand(stranger.Id, album.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            Assert.Single(await StoredData.Albums.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_AlbumWithoutPictures_RemovesItWithoutAnEvent()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            album.Pictures = null;
            await SeedAsync(owner, album);

            var result = await CreateHandler().Handle(new DeleteAlbumCommand(owner.Id, album.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<DeletePicturesEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_AlbumDeletedConcurrently_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, album);
            Database.SavingChanges += (_, _) => Database.Albums.ExecuteDelete();

            var result = await CreateHandler().Handle(new DeleteAlbumCommand(owner.Id, album.Id), TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }

        [Fact]
        public async Task Handle_RequestCanceled_IsNotReportedAsAFailure()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, album);
            using var cancellation = new CancellationTokenSource();
            _eventBus
                .When(bus => bus.PublishAsync(Arg.Any<DeletePicturesEvent>(), Arg.Any<CancellationToken>()))
                .Do(_ => cancellation.Cancel());

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                CreateHandler().Handle(new DeleteAlbumCommand(owner.Id, album.Id), cancellation.Token).AsTask());
        }
    }
}
