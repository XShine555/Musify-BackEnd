using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Services
{
    public sealed class UploadIntentValidatorTests : HandlerTestBase
    {
        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        readonly User _owner = TestEntities.User();

        UploadIntentValidator CreateValidator() => new UploadIntentValidator(Database, _storageService, TestClock.Create());

        [Fact]
        public async Task ValidateAndLoadAsync_UploadedObjectWithinLimits_ReturnsTheIntent()
        {
            _storageService
                .HeadObjectAsync("bucket", "temp/object.webp", Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 2048));

            var intent = TestEntities.UploadIntent(_owner.Id, bucket: "bucket", key: "temp/object.webp");
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(intent.Id, result.AssertSuccess<UploadIntent>().Id);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_PurposeDoesNotMatch_ReturnsValidationError()
        {
            var intent = TestEntities.UploadIntent(_owner.Id, purpose: UploadIntentPurpose.TrackAudio);
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_IntentMissing_ReturnsNotFound()
        {
            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), Guid.NewGuid(), _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_IntentBelongsToAnotherUser_ReturnsNotFound()
        {
            var stranger = TestEntities.User(2, "stranger");
            var intent = TestEntities.UploadIntent(_owner.Id);
            await SeedAsync(_owner, stranger, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, stranger.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_AlreadyConsumed_ReturnsConflict()
        {
            var intent = TestEntities.UploadIntent(_owner.Id, status: UploadIntentStatus.Consumed);
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_PastExpiry_ReturnsValidationError()
        {
            var intent = TestEntities.UploadIntent(_owner.Id, expiresAt: TestClock.Now.AddMinutes(-1));
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_ObjectNeverUploaded_ReturnsNotFound()
        {
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((ObjectMetaData?)null);

            var intent = TestEntities.UploadIntent(_owner.Id);
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_UploadedObjectExceedsMaxSize_ReturnsValidationError()
        {
            var config = TestConfigurations.UploadIntent();
            config.MaxPictureUploadBytes = 1024;

            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 2048));

            var intent = TestEntities.UploadIntent(_owner.Id);
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(config, intent.Id, _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task CheckQuotaAsync_WithinLimits_ReturnsSuccess()
        {
            await SeedAsync(_owner);

            var result = await CreateValidator().CheckQuotaAsync(TestConfigurations.UploadIntent(), _owner.Id, requiredBytes: 1024, requiredIntentCount: 1, TestContext.Current.CancellationToken);

            result.AssertSuccess();
        }

        [Fact]
        public async Task CheckQuotaAsync_TooManyActiveIntents_ReturnsValidationError()
        {
            var config = TestConfigurations.UploadIntent();
            config.MaxActiveUploadIntentsPerUser = 1;
            await SeedAsync(_owner, TestEntities.UploadIntent(_owner.Id));

            var result = await CreateValidator().CheckQuotaAsync(config, _owner.Id, requiredBytes: 1, requiredIntentCount: 1, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task CheckQuotaAsync_ExpiredOrConsumedIntentsDoNotCountTowardsTheLimit()
        {
            var config = TestConfigurations.UploadIntent();
            config.MaxActiveUploadIntentsPerUser = 1;
            await SeedAsync(
                _owner,
                TestEntities.UploadIntent(_owner.Id, status: UploadIntentStatus.Expired),
                TestEntities.UploadIntent(_owner.Id, status: UploadIntentStatus.Consumed));

            var result = await CreateValidator().CheckQuotaAsync(config, _owner.Id, requiredBytes: 1, requiredIntentCount: 1, TestContext.Current.CancellationToken);

            result.AssertSuccess();
        }

        [Fact]
        public async Task CheckQuotaAsync_IntentsWhoseUrlExpiredDoNotCountTowardsTheLimit()
        {
            var config = TestConfigurations.UploadIntent();
            config.MaxActiveUploadIntentsPerUser = 1;
            var abandoned = TestEntities.UploadIntent(_owner.Id, expiresAt: TestClock.Now.AddMinutes(20));
            abandoned.CreatedAt = TestClock.Now.AddSeconds(-config.UploadUrlExpiresInSeconds - 1);
            await SeedAsync(_owner, abandoned);

            var result = await CreateValidator().CheckQuotaAsync(config, _owner.Id, requiredBytes: 1, requiredIntentCount: 1, TestContext.Current.CancellationToken);

            result.AssertSuccess();
        }

        [Theory]
        [InlineData(UploadIntentPurpose.TrackPicture, 10 * 1024 * 1024, true)]
        [InlineData(UploadIntentPurpose.TrackPicture, 10 * 1024 * 1024 + 1, false)]
        [InlineData(UploadIntentPurpose.TrackAudio, 10 * 1024 * 1024 + 1, true)]
        public async Task ValidateAndLoadAsync_PicturesHaveTheirOwnSizeLimit(
            UploadIntentPurpose purpose,
            long sizeBytes,
            bool isAccepted)
        {
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("application/octet-stream", sizeBytes));
            var intent = TestEntities.UploadIntent(_owner.Id, purpose);
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, _owner.Id, purpose, TestContext.Current.CancellationToken);

            Assert.Equal(isAccepted, result.Value is UploadIntent);
        }
    }
}
