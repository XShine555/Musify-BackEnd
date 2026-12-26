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
    public sealed class RequestTrackPictureUploadCommandHandlerTests : HandlerTestBase
    {
        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        RequestTrackPictureUploadCommandHandler CreateHandler(UploadIntentConfiguration? uploadIntentConfig = null)
        {
            _storageService
                .GetUploadUrlAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
                .Returns("https://storage.musify.test/presigned-upload");

            return new RequestTrackPictureUploadCommandHandler(
                Database,
                new UploadIntentValidator(Database, _storageService, TestClock.Create()),
                _storageService,
                NoOpLogger<RequestTrackPictureUploadCommandHandler>(),
                TestConfigurations.Storage(),
                TestConfigurations.Track(),
                uploadIntentConfig ?? TestConfigurations.UploadIntent(),
                TestClock.Create());
        }

        [Fact]
        public async Task Handle_UserExists_IssuesUploadUrlAndCreatesIntent()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new RequestTrackPictureUploadCommand(user.Id, ".WEBP", "image/webp");

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var upload = result.AssertSuccess<TrackPictureUploadResponse>();
            Assert.Equal("https://storage.musify.test/presigned-upload", upload.UploadUrl);
            var intent = await StoredData.UploadIntents.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(upload.IntentId, intent.Id);
            Assert.Equal(user.Id, intent.UserId);
            Assert.Equal(UploadIntentPurpose.TrackPicture, intent.Purpose);
            Assert.EndsWith(".webp", intent.Key, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Handle_UserMissing_ReturnsNotFound()
        {
            var command = new RequestTrackPictureUploadCommand(404, "webp", "image/webp");

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_UserOverByteQuota_ReturnsValidationErrorAndCreatesNoIntent()
        {
            var config = TestConfigurations.UploadIntent();
            config.MaxActiveUploadBytesPerUser = 100;

            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new RequestTrackPictureUploadCommand(user.Id, "webp", "image/webp", ExpectedSizeBytes: 1_000_000);

            var result = await CreateHandler(config).Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
            Assert.Empty(await StoredData.UploadIntents.ToListAsync(TestContext.Current.CancellationToken));
        }
    }
}
