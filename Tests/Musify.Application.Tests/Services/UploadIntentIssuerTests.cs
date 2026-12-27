using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Musify.Application.Tests.Services
{
    public sealed class UploadIntentIssuerTests : HandlerTestBase
    {
        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        UploadIntentIssuer CreateIssuer() =>
            TestUploadIntentIssuer.Create(Database, _storageService, TestConfigurations.UploadIntent());

        [Theory]
        [InlineData(UploadIntentPurpose.TrackPicture, "Tracks", 10 * 1024 * 1024)]
        [InlineData(UploadIntentPurpose.TrackAudio, "Tracks", 100 * 1024 * 1024)]
        [InlineData(UploadIntentPurpose.AlbumPicture, "Albums", 10 * 1024 * 1024)]
        [InlineData(UploadIntentPurpose.PlayListPicture, "PlayLists", 10 * 1024 * 1024)]
        public async Task IssueAsync_EachPurposeHasItsFolderAndDefaultSize(
            UploadIntentPurpose purpose,
            string folder,
            long defaultSizeBytes)
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var result = await CreateIssuer().IssueAsync(
                user.Id,
                [new UploadRequest(purpose, ".EXT", "type/subtype", ExpectedSizeBytes: null)],
                TestContext.Current.CancellationToken);

            var upload = Assert.Single(result.AssertSuccess<IReadOnlyList<IssuedUpload>>());
            var intent = await StoredData.UploadIntents.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(upload.IntentId, intent.Id);
            Assert.Equal(purpose, intent.Purpose);
            Assert.Equal($"temporal/{user.Id}/{folder}/{upload.ObjectName}", intent.Key);
            Assert.EndsWith(".ext", upload.ObjectName, StringComparison.Ordinal);
            Assert.Equal(defaultSizeBytes, intent.ExpectedSizeBytes);
        }

        [Fact]
        public async Task IssueAsync_SeveralUploads_ReturnsThemInTheOrderOfTheRequests()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var result = await CreateIssuer().IssueAsync(
                user.Id,
                [
                    new UploadRequest(UploadIntentPurpose.TrackPicture, "webp", "image/webp", ExpectedSizeBytes: 1),
                    new UploadRequest(UploadIntentPurpose.TrackAudio, "mp3", "audio/mpeg", ExpectedSizeBytes: 2)
                ],
                TestContext.Current.CancellationToken);

            var uploads = result.AssertSuccess<IReadOnlyList<IssuedUpload>>();
            Assert.Equal(["image/webp", "audio/mpeg"], uploads.Select(upload => upload.ContentType));
        }

        [Fact]
        public async Task IssueAsync_StorageFails_ReturnsFailureAndStoresNothing()
        {
            var user = TestEntities.User();
            await SeedAsync(user);
            _storageService
                .GetUploadUrlAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
                .ThrowsAsync(new InvalidOperationException("Storage is down"));

            var result = await CreateIssuer().IssueAsync(
                user.Id,
                [new UploadRequest(UploadIntentPurpose.AlbumPicture, "webp", "image/webp", ExpectedSizeBytes: 1)],
                TestContext.Current.CancellationToken);

            result.AssertError<Failure>();
            Assert.False(await StoredData.UploadIntents.AnyAsync(TestContext.Current.CancellationToken));
        }
    }
}
