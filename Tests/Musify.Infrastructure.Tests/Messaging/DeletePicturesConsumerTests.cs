using MassTransit;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Consumers;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class DeletePicturesConsumerTests : IAsyncLifetime
    {
        const string Bucket = "bucket";

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        readonly User _owner = TestEntities.User();

        readonly List<string> _deletedKeys = [];

        TestDatabase _database = null!;

        CancellationToken Token => TestContext.Current.CancellationToken;

        public async ValueTask InitializeAsync()
        {
            _database = await TestDatabase.CreateAsync();
            _database.Users.Add(_owner);
            await _database.SaveChangesAsync(Token);

            _storageService
                .When(storage => storage.RemoveFileAsync(Bucket, Arg.Any<string>(), Arg.Any<CancellationToken>()))
                .Do(call => _deletedKeys.Add(call.ArgAt<string>(1)));
        }

        public ValueTask DisposeAsync() => _database.DisposeAsync();

        async Task ConsumeAsync(DeletePicturesEvent message)
        {
            var context = Substitute.For<ConsumeContext<DeletePicturesEvent>>();
            context.Message.Returns(message);
            context.CancellationToken.Returns(Token);

            await new DeletePicturesConsumer(
                    _database,
                    _storageService,
                    new ApplicationStorageConfiguration { Bucket = Bucket },
                    new TrackConfiguration(),
                    new AlbumConfiguration(),
                    new PlayListConfiguration(),
                    NullLogger<DeletePicturesConsumer>.Instance)
                .Consume(context);
        }

        DeletePicturesEvent CreateMessage(UploadIntentPurpose purpose, string? originalKey) => new DeletePicturesEvent(
            purpose, _owner.Id, originalKey, "original.webp", "small.webp", "medium.webp", "large.webp");

        [Theory]
        [InlineData(UploadIntentPurpose.TrackPicture, "Tracks")]
        [InlineData(UploadIntentPurpose.AlbumPicture, "Albums")]
        [InlineData(UploadIntentPurpose.PlayListPicture, "PlayLists")]
        public async Task UnusedPictures_AreDeletedFromWhereTheyWereUploaded(UploadIntentPurpose purpose, string folder)
        {
            var originalKey = $"uploads/77/{folder}/OriginalPictures/original.webp";

            await ConsumeAsync(CreateMessage(purpose, originalKey));

            Assert.Equal(
                [
                    originalKey,
                    $"{folder}/SmallPictures/small.webp",
                    $"{folder}/MediumPictures/medium.webp",
                    $"{folder}/LargePictures/large.webp"
                ],
                _deletedKeys);
        }

        [Theory]
        [InlineData(UploadIntentPurpose.TrackPicture)]
        [InlineData(UploadIntentPurpose.AlbumPicture)]
        [InlineData(UploadIntentPurpose.PlayListPicture)]
        public async Task PicturesThatARowStillUses_AreKept(UploadIntentPurpose purpose)
        {
            // Only the small picture is not in the row.
            _database.AddRange(
                TestEntities.Track(_owner, pictures: new TrackPictures
                {
                    OriginalName = "original.webp",
                    SmallName = "other.webp",
                    MediumName = "medium.webp",
                    LargeName = "large.webp"
                }),
                TestEntities.Album(_owner.Id, pictures: new AlbumPictures
                {
                    OriginalName = "original.webp",
                    SmallName = "other.webp",
                    MediumName = "medium.webp",
                    LargeName = "large.webp"
                }),
                TestEntities.PlayList(_owner.Id, pictures: new PlayListPictures
                {
                    OriginalName = "original.webp",
                    SmallName = "other.webp",
                    MediumName = "medium.webp",
                    LargeName = "large.webp"
                }));
            await _database.SaveChangesAsync(Token);

            await ConsumeAsync(CreateMessage(purpose, originalKey: null));

            Assert.EndsWith("/SmallPictures/small.webp", Assert.Single(_deletedKeys));
        }

        [Fact]
        public async Task DefaultPictures_AreNeverDeleted()
        {
            var routes = new TrackConfiguration().Routes;

            await ConsumeAsync(new DeletePicturesEvent(
                UploadIntentPurpose.TrackPicture,
                _owner.Id,
                routes.BuildOriginalPicturePath(_owner.Id, routes.PresetOriginalPicture),
                routes.PresetOriginalPicture,
                routes.PresetSmallPicture,
                routes.PresetMediumPicture,
                routes.PresetLargePicture));

            Assert.Empty(_deletedKeys);
        }

        [Fact]
        public async Task MissingNames_AreIgnored()
        {
            await ConsumeAsync(new DeletePicturesEvent(
                UploadIntentPurpose.TrackPicture, _owner.Id, null, null, null, string.Empty, null));

            Assert.Empty(_deletedKeys);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("uploads/77/Albums/OriginalPictures/previous.webp")]
        public async Task OriginalWithoutItsKey_IsDeletedFromTheOwnerAndTheUploader(string? originalKey)
        {
            var uploader = TestEntities.User(2, "uploader");
            _database.AddRange(
                uploader,
                TestEntities.UploadIntent(
                    uploader.Id,
                    UploadIntentPurpose.AlbumPicture,
                    objectName: "original.webp",
                    status: UploadIntentStatus.Consumed));
            await _database.SaveChangesAsync(Token);

            await ConsumeAsync(CreateMessage(UploadIntentPurpose.AlbumPicture, originalKey));

            Assert.Equal(
                ["uploads/2/Albums/OriginalPictures/original.webp", "uploads/1/Albums/OriginalPictures/original.webp"],
                _deletedKeys.Where(key => key.StartsWith("uploads/", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task AudioPurpose_IsRejectedWithoutDeleting()
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => ConsumeAsync(CreateMessage(UploadIntentPurpose.TrackAudio, originalKey: null)));

            Assert.Empty(_deletedKeys);
        }
    }
}
