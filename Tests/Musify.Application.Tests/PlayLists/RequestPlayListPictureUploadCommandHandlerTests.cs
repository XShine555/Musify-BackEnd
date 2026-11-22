using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class RequestPlayListPictureUploadCommandHandlerTests : HandlerTestBase
    {
        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        RequestPlayListPictureUploadCommandHandler CreateHandler(UploadIntentConfiguration? uploadIntentConfig = null)
        {
            _storageService
                .GetUploadUrlAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
                .Returns("https://storage.musify.test/presigned-upload");

            return new RequestPlayListPictureUploadCommandHandler(
                Database,
                new UploadIntentValidator(Database, _storageService, TestClock.Create()),
                _storageService,
                NoOpLogger<RequestPlayListPictureUploadCommandHandler>(),
                TestConfigurations.Storage(),
                TestConfigurations.PlayList(),
                uploadIntentConfig ?? TestConfigurations.UploadIntent(),
                TestClock.Create());
        }

        [Fact]
        public async Task Handle_UserExists_IssuesUploadUrlAndCreatesIntent()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new RequestPlayListPictureUploadCommand(user.Id, "webp", "image/webp");

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("https://storage.musify.test/presigned-upload", result.AssertSuccess<PlayListPictureUploadResponse>().UploadUrl);
            Assert.Single(await Database.UploadIntents.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_UserMissing_ReturnsNotFound()
        {
            var command = new RequestPlayListPictureUploadCommand(404, "webp", "image/webp");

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

            var command = new RequestPlayListPictureUploadCommand(user.Id, "webp", "image/webp", ExpectedSizeBytes: 1_000_000);

            var result = await CreateHandler(config).Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
            Assert.Empty(await Database.UploadIntents.ToListAsync(TestContext.Current.CancellationToken));
        }
    }
}
