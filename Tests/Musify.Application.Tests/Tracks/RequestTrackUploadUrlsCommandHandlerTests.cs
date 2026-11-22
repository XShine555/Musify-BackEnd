using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class RequestTrackUploadUrlsCommandHandlerTests : HandlerTestBase
    {
        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        RequestTrackUploadUrlsCommandHandler CreateHandler(UploadIntentConfiguration? uploadIntentConfig = null)
        {
            _storageService
                .GetUploadUrlAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
                .Returns("https://storage.musify.test/presigned-upload");

            return new RequestTrackUploadUrlsCommandHandler(
                Database,
                new UploadIntentValidator(Database, _storageService, TestClock.Create()),
                _storageService,
                NoOpLogger<RequestTrackUploadUrlsCommandHandler>(),
                TestConfigurations.Storage(),
                TestConfigurations.Track(),
                uploadIntentConfig ?? TestConfigurations.UploadIntent(),
                TestClock.Create());
        }

        [Fact]
        public async Task Handle_UserExists_IssuesBothUploadUrlsAndCreatesIntents()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new RequestTrackUploadUrlsCommand(user.Id, "webp", "image/webp", "mp3", "audio/mpeg");

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("https://storage.musify.test/presigned-upload", result.AssertSuccess<TrackUploadUrlsResponse>().PictureUploadUrl);
            Assert.Equal("https://storage.musify.test/presigned-upload", result.AssertSuccess<TrackUploadUrlsResponse>().AudioUploadUrl);

            var intents = await Database.UploadIntents.Where(intent => intent.UserId == user.Id).ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(2, intents.Count);
            Assert.Contains(intents, intent => intent.Purpose == UploadIntentPurpose.TrackPicture);
            Assert.Contains(intents, intent => intent.Purpose == UploadIntentPurpose.TrackAudio);
        }

        [Fact]
        public async Task Handle_UserMissing_ReturnsNotFound()
        {
            var command = new RequestTrackUploadUrlsCommand(404, "webp", "image/webp", "mp3", "audio/mpeg");

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_UserAtActiveIntentLimit_ReturnsValidationErrorAndCreatesNothing()
        {
            var config = TestConfigurations.UploadIntent();
            config.MaxActiveUploadIntentsPerUser = 1;

            var user = TestEntities.User();
            await SeedAsync(user, TestEntities.UploadIntent(user.Id));

            var command = new RequestTrackUploadUrlsCommand(user.Id, "webp", "image/webp", "mp3", "audio/mpeg");

            var result = await CreateHandler(config).Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
            Assert.Equal(1, await Database.UploadIntents.CountAsync(TestContext.Current.CancellationToken));
        }
    }
}
