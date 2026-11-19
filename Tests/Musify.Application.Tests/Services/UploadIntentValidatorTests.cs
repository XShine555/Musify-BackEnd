using ErrorOr;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Tests.TestSupport;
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

            Assert.False(result.IsError);
            Assert.Equal(intent.Id, result.Value.Id);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_PurposeDoesNotMatch_ReturnsValidationError()
        {
            var intent = TestEntities.UploadIntent(_owner.Id, purpose: UploadIntentPurpose.TrackAudio);
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_IntentMissing_ReturnsNotFound()
        {
            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), Guid.NewGuid(), _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_IntentBelongsToAnotherUser_ReturnsNotFound()
        {
            var stranger = TestEntities.User(2, "stranger");
            var intent = TestEntities.UploadIntent(_owner.Id);
            await SeedAsync(_owner, stranger, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, stranger.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_AlreadyConsumed_ReturnsConflict()
        {
            var intent = TestEntities.UploadIntent(_owner.Id, status: UploadIntentStatus.Consumed);
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_PastExpiry_ReturnsValidationError()
        {
            var intent = TestEntities.UploadIntent(_owner.Id, expiresAt: TestClock.Now.AddMinutes(-1));
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(TestConfigurations.UploadIntent(), intent.Id, _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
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

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        }

        [Fact]
        public async Task ValidateAndLoadAsync_UploadedObjectExceedsMaxSize_ReturnsValidationError()
        {
            var config = TestConfigurations.UploadIntent();
            config.MaxUploadBytes = 1024;

            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 2048));

            var intent = TestEntities.UploadIntent(_owner.Id);
            await SeedAsync(_owner, intent);

            var result = await CreateValidator().ValidateAndLoadAsync(config, intent.Id, _owner.Id, UploadIntentPurpose.TrackPicture, TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        }

        [Fact]
        public async Task CheckQuotaAsync_WithinLimits_ReturnsSuccess()
        {
            await SeedAsync(_owner);

            var result = await CreateValidator().CheckQuotaAsync(TestConfigurations.UploadIntent(), _owner.Id, requiredBytes: 1024, requiredIntentCount: 1, TestContext.Current.CancellationToken);

            Assert.False(result.IsError);
        }

        [Fact]
        public async Task CheckQuotaAsync_TooManyActiveIntents_ReturnsValidationError()
        {
            var config = TestConfigurations.UploadIntent();
            config.MaxActiveUploadIntentsPerUser = 1;
            await SeedAsync(_owner, TestEntities.UploadIntent(_owner.Id));

            var result = await CreateValidator().CheckQuotaAsync(config, _owner.Id, requiredBytes: 1, requiredIntentCount: 1, TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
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

            Assert.False(result.IsError);
        }
    }
}
