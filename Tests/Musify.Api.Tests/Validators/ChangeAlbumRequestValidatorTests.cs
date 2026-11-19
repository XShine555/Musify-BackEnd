using Musify.Api.DataTransferObjects.Albums;
using Musify.Api.Validators.Albums;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Api.Tests.Validators
{
    public sealed class ChangeAlbumRequestValidatorTests
    {
        readonly ChangeAlbumRequestValidator _validator = new ChangeAlbumRequestValidator(TestClock.Create());

        [Fact]
        public void Validate_ValidRequest_Passes()
        {
            var result = _validator.Validate(new ChangeAlbumRequest("My Album", "A short description", 2024));

            Assert.True(result.IsValid);
        }

        [Fact]
        public void Validate_NullDescriptionAndReleaseYear_Passes()
        {
            var result = _validator.Validate(new ChangeAlbumRequest("My Album", null, null));

            Assert.True(result.IsValid);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_MissingTitle_Fails(string? title)
        {
            var result = _validator.Validate(new ChangeAlbumRequest(title!, null, null));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangeAlbumRequest.Title));
        }

        [Fact]
        public void Validate_TitleOverMaxLength_Fails()
        {
            var result = _validator.Validate(new ChangeAlbumRequest(new string('a', 201), null, null));

            Assert.False(result.IsValid);
        }

        [Fact]
        public void Validate_DescriptionOverMaxLength_Fails()
        {
            var result = _validator.Validate(new ChangeAlbumRequest("Title", new string('a', 257), null));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangeAlbumRequest.Description));
        }

        [Fact]
        public void Validate_ReleaseYearBeforeTheEarliestBoundary_Fails()
        {
            var result = _validator.Validate(new ChangeAlbumRequest("Title", null, AlbumReleaseYear.Earliest - 1));

            Assert.False(result.IsValid);
        }

        [Fact]
        public void Validate_ReleaseYearAtTheEarliestBoundary_Passes()
        {
            var result = _validator.Validate(new ChangeAlbumRequest("Title", null, AlbumReleaseYear.Earliest));

            Assert.True(result.IsValid);
        }

        [Fact]
        public void Validate_ReleaseYearAtTheLatestBoundary_Passes()
        {
            var result = _validator.Validate(new ChangeAlbumRequest("Title", null, AlbumReleaseYear.GetLatest(TestClock.Create())));

            Assert.True(result.IsValid);
        }

        [Fact]
        public void Validate_ReleaseYearPastTheLatestBoundary_Fails()
        {
            var result = _validator.Validate(new ChangeAlbumRequest("Title", null, AlbumReleaseYear.GetLatest(TestClock.Create()) + 1));

            Assert.False(result.IsValid);
        }
    }
}
