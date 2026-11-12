using ErrorOr;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Domain.ValueObjects;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class UpdateTrackCommandHandlerTests : HandlerTestBase
    {
        private readonly IEventBus eventBus = Substitute.For<IEventBus>();
        private readonly IStorageService storageService = Substitute.For<IStorageService>();

        private UpdateTrackCommandHandler CreateHandler() => new(
            Database,
            eventBus,
            new UploadIntentValidator(Database, storageService),
            NoOpLogger<UpdateTrackCommandHandler>(),
            TestConfigurations.Storage(),
            TestConfigurations.Track(),
            TestConfigurations.UploadIntent());

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Handle_EmptyTitle_RejectsWithoutChangingTrack(string title)
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, "Original", tags: [Genre.Pop]);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new UpdateTrackCommand(owner.Id, track.Id, title, [Genre.Rock], null),
                TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
            Assert.Equal("Original", track.Title);
        }

        [Fact]
        public async Task Handle_OwnerUpdatesTitleAndGenres_LeavesOtherTrackDataUnchanged()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, "Old Title", isExplicit: true, tags: [Genre.Pop]);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new UpdateTrackCommand(owner.Id, track.Id, "  New Title  ", [Genre.Rock, Genre.Indie], null),
                TestContext.Current.CancellationToken);

            Assert.False(result.IsError, string.Join("; ", result.Errors.Select(error => error.Description)));
            Assert.Equal("New Title", result.Value.Title);
            Assert.Equal([Genre.Rock, Genre.Indie], result.Value.Tags);
            Assert.True(result.Value.IsExplicit);

            var stored = await Database.Tracks.FindAsync([track.Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal("NEW TITLE", stored.NormalizedTitle);
            Assert.Equal("original.webp", stored.Pictures.OriginalName);
            Assert.Equal("original.mp3", stored.Audio.OriginalName);
            Assert.Equal(2, stored.Tags.Count);
            await eventBus.DidNotReceive().PublishAsync(
                Arg.Any<UpdateTrackPictureSourceEvent>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_ValidPictureIntent_PublishesPictureWorkflowEvent()
        {
            storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));

            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            var intent = TestEntities.UploadIntent(owner.Id, objectName: "new-cover.webp");
            await SeedAsync(owner, track, intent);

            var result = await CreateHandler().Handle(
                new UpdateTrackCommand(owner.Id, track.Id, "Updated", [Genre.Jazz], intent.Id),
                TestContext.Current.CancellationToken);

            Assert.False(result.IsError, string.Join("; ", result.Errors.Select(error => error.Description)));
            await eventBus.Received(1).PublishAsync(
                Arg.Is<UpdateTrackPictureSourceEvent>(message =>
                    message.TrackId == track.Id
                    && message.PictureIntentId == intent.Id
                    && message.PictureSourceKey == intent.Key
                    && message.PictureDestinationKey.EndsWith("new-cover.webp", StringComparison.Ordinal)),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_PictureIntentForAnotherPurpose_ReturnsValidationError()
        {
            storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));

            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            var intent = TestEntities.UploadIntent(owner.Id, UploadIntentPurpose.PlayListPicture);
            await SeedAsync(owner, track, intent);

            var result = await CreateHandler().Handle(
                new UpdateTrackCommand(owner.Id, track.Id, "Updated", [Genre.Jazz], intent.Id),
                TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
            await eventBus.DidNotReceive().PublishAsync(
                Arg.Any<UpdateTrackPictureSourceEvent>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_IncompatibleGenres_ReturnsValidationError()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new UpdateTrackCommand(owner.Id, track.Id, "Updated", [Genre.Classical, Genre.Metal], null),
                TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(
                new UpdateTrackCommand(1, Guid.NewGuid(), "Updated", [Genre.Jazz], null),
                TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsUnauthorized()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, stranger, track);

            var result = await CreateHandler().Handle(
                new UpdateTrackCommand(stranger.Id, track.Id, "Hijacked", [Genre.Jazz], null),
                TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.Unauthorized, result.FirstError.Type);
        }
    }
}
