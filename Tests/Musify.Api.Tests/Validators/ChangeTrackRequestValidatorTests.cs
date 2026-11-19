using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.Validators.Tracks;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Api.Tests.Validators
{
    public sealed class ChangeTrackRequestValidatorTests
    {
        readonly ChangeTrackRequestValidator _validator = new ChangeTrackRequestValidator();

        [Fact]
        public void Validate_ValidRequest_Passes()
        {
            var result = _validator.Validate(new ChangeTrackRequest("Title", [Genre.Rock, Genre.Indie]));

            Assert.True(result.IsValid);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_MissingTitle_Fails(string? title)
        {
            var result = _validator.Validate(new ChangeTrackRequest(title!, [Genre.Rock]));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangeTrackRequest.Title));
        }

        [Fact]
        public void Validate_TitleOverMaxLength_Fails()
        {
            var result = _validator.Validate(new ChangeTrackRequest(new string('a', 201), [Genre.Rock]));

            Assert.False(result.IsValid);
        }

        [Fact]
        public void Validate_MissingTags_Fails()
        {
            var result = _validator.Validate(new ChangeTrackRequest("Title", null!));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangeTrackRequest.Tags));
        }

        [Fact]
        public void Validate_EmptyTags_Fails()
        {
            var result = _validator.Validate(new ChangeTrackRequest("Title", []));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangeTrackRequest.Tags));
        }

        [Fact]
        public void Validate_UndefinedGenre_Fails()
        {
            var result = _validator.Validate(new ChangeTrackRequest("Title", [(Genre)9999]));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangeTrackRequest.Tags));
        }

        [Fact]
        public void Validate_IncompatibleGenres_Fails()
        {
            var result = _validator.Validate(new ChangeTrackRequest("Title", [Genre.Classical, Genre.Metal]));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangeTrackRequest.Tags));
        }
    }
}
