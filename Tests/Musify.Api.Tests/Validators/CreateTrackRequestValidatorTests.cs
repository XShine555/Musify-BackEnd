using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.Validators.Tracks;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Api.Tests.Validators
{
    public sealed class CreateTrackRequestValidatorTests
    {
        static readonly CreateTrackRequest _validRequest =
            new CreateTrackRequest("Title", Guid.NewGuid(), Guid.NewGuid(), [Genre.Rock]);

        static IEnumerable<string> GetInvalidProperties(CreateTrackRequest request) =>
            new CreateTrackRequestValidator().Validate(request).Errors.Select(error => error.PropertyName).Distinct();

        [Fact]
        public void Validate_ValidRequest_Passes() => Assert.Empty(GetInvalidProperties(_validRequest));

        [Theory]
        [InlineData(0, false)]
        [InlineData(1, true)]
        [InlineData(200, true)]
        [InlineData(201, false)]
        public void Validate_TitleLength_IsLimited(int length, bool isValid)
        {
            var invalidProperties = GetInvalidProperties(_validRequest with { Title = new string('a', length) });

            Assert.Equal(isValid ? [] : [nameof(CreateTrackRequest.Title)], invalidProperties);
        }

        [Fact]
        public void Validate_MissingUploads_Fails()
        {
            var invalidProperties = GetInvalidProperties(
                _validRequest with { PictureIntentId = Guid.Empty, AudioIntentId = Guid.Empty });

            Assert.Equal([nameof(CreateTrackRequest.PictureIntentId), nameof(CreateTrackRequest.AudioIntentId)], invalidProperties);
        }

        [Fact]
        public void Validate_NoTags_Fails() =>
            Assert.Equal([nameof(CreateTrackRequest.Tags)], GetInvalidProperties(_validRequest with { Tags = [] }));

        [Fact]
        public void Validate_IncompatibleTags_Fails() =>
            Assert.Equal(
                [nameof(CreateTrackRequest.Tags)],
                GetInvalidProperties(_validRequest with { Tags = [Genre.Classical, Genre.Metal] }));
    }
}
