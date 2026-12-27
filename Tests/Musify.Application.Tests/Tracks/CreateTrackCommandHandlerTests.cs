using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class CreateTrackCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        CreateTrackCommandHandler CreateHandler()
        {
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));

            return new CreateTrackCommandHandler(
                Database,
                TestPictureServices.CreateStarter(Database, _eventBus, _storageService),
                NoOpLogger<CreateTrackCommandHandler>(),
                TestConfigurations.Storage(),
                TestConfigurations.Track());
        }

        sealed record SeededIntents(UploadIntent Picture, UploadIntent Audio);

        static SeededIntents SeedIntents(long userId) =>
            new(TestEntities.UploadIntent(userId, UploadIntentPurpose.TrackPicture, objectName: "cover.webp"),
             TestEntities.UploadIntent(userId, UploadIntentPurpose.TrackAudio, objectName: "song.mp3"));

        [Fact]
        public async Task Handle_ValidIntents_CreatesTrackAndPublishesEvent()
        {
            var user = TestEntities.User();
            var (picture, audio) = SeedIntents(user.Id);
            await SeedAsync(user, picture, audio);

            var command = new CreateTrackCommand(user.Id, "My Song", picture.Id, audio.Id, [Genre.Pop, Genre.Rock], IsExplicit: false);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("My Song", result.AssertSuccess<TrackApplicationResponse>().Title);
            var localResponse = Assert.IsType<TrackApplicationResponse>(result.Value);
            Assert.Equal(user.Id, localResponse.OwnerUserId);
            Assert.Equal([Genre.Pop, Genre.Rock], localResponse.Tags);
            await _eventBus.Received(1).PublishAsync(Arg.Any<Musify.Application.Events.CreateTrackResourcesEvent>(), Arg.Any<CancellationToken>());

            var stored = await Database.Tracks.FindAsync([result.AssertSuccess<TrackApplicationResponse>().Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal(ProcessingStatus.Pending, stored.Audio.TranscodeStatus);
            Assert.Equal($"uploads/{user.Id}/Tracks/OriginalPictures/cover.webp", stored.Pictures.OriginalKey);
            Assert.Equal($"uploads/{user.Id}/Tracks/OriginalAudios/song.mp3", stored.Audio.OriginalKey);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Handle_StoresExplicitFlag(bool isExplicit)
        {
            var user = TestEntities.User();
            var (picture, audio) = SeedIntents(user.Id);
            await SeedAsync(user, picture, audio);

            var command = new CreateTrackCommand(user.Id, "My Song", picture.Id, audio.Id, [Genre.Pop], IsExplicit: isExplicit);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(isExplicit, result.AssertSuccess<TrackApplicationResponse>().IsExplicit);
            var stored = await Database.Tracks.FindAsync([result.AssertSuccess<TrackApplicationResponse>().Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal(isExplicit, stored.IsExplicit);
        }

        [Fact]
        public async Task Handle_NoTags_ReturnsValidationError()
        {
            var user = TestEntities.User();
            var (picture, audio) = SeedIntents(user.Id);
            await SeedAsync(user, picture, audio);

            var command = new CreateTrackCommand(user.Id, "My Song", picture.Id, audio.Id, [], IsExplicit: false);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task Handle_SameIntentForPictureAndAudio_ReturnsValidationError()
        {
            var user = TestEntities.User();
            var (picture, _) = SeedIntents(user.Id);
            await SeedAsync(user, picture);

            var command = new CreateTrackCommand(user.Id, "My Song", picture.Id, picture.Id, [Genre.Pop], IsExplicit: false);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
        }

        [Fact]
        public async Task Handle_IncompatibleTags_ReturnsValidationError()
        {
            var user = TestEntities.User();
            var (picture, audio) = SeedIntents(user.Id);
            await SeedAsync(user, picture, audio);

            var command = new CreateTrackCommand(user.Id, "My Song", picture.Id, audio.Id, [Genre.Classical, Genre.Metal], IsExplicit: false);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task Handle_UserMissing_ReturnsNotFound()
        {
            var command = new CreateTrackCommand(404, "Orphan Song", Guid.NewGuid(), Guid.NewGuid(), [Genre.Pop], IsExplicit: false);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_PictureIntentBelongsToAnotherUser_ReturnsError()
        {
            var user = TestEntities.User(1, "user");
            var otherUser = TestEntities.User(2, "other");
            var (picture, audio) = SeedIntents(otherUser.Id);
            await SeedAsync(user, otherUser, picture, audio);

            var command = new CreateTrackCommand(user.Id, "My Song", picture.Id, audio.Id, [Genre.Pop], IsExplicit: false);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertError<IAppError>();
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<Musify.Application.Events.CreateTrackResourcesEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_AudioIntentAlreadyConsumed_ReturnsError()
        {
            var user = TestEntities.User();
            var picture = TestEntities.UploadIntent(user.Id, UploadIntentPurpose.TrackPicture, objectName: "cover.webp");
            var audio = TestEntities.UploadIntent(user.Id, UploadIntentPurpose.TrackAudio, objectName: "song.mp3", status: UploadIntentStatus.Consumed);
            await SeedAsync(user, picture, audio);

            var command = new CreateTrackCommand(user.Id, "My Song", picture.Id, audio.Id, [Genre.Pop], IsExplicit: false);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
        }

        [Fact]
        public async Task Handle_IntentConsumedConcurrently_ReturnsConflictAndPersistsNoTrack()
        {
            var user = TestEntities.User();
            var (picture, audio) = SeedIntents(user.Id);
            await SeedAsync(user, picture, audio);
            ConcurrentIntentChange.ChangeStatusOnPublish<Musify.Application.Events.CreateTrackResourcesEvent>(_eventBus, Database, UploadIntentStatus.Consumed);

            var result = await CreateHandler().Handle(
                new CreateTrackCommand(user.Id, "My Song", picture.Id, audio.Id, [Genre.Pop], IsExplicit: false),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);

            // The next save of the same scope must not store what is left of the failed creation.
            await Database.SaveChangesAsync(TestContext.Current.CancellationToken);
            Assert.False(await StoredData.Tracks.AnyAsync(TestContext.Current.CancellationToken));
        }
    }
}
