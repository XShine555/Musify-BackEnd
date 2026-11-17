using Musify.Api.DataTransferObjects.Albums;
using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.Validators.Albums;
using Musify.Api.Validators.PlayLists;
using Musify.Api.Validators.Tracks;
using Xunit;

namespace Musify.Api.Tests.Validators
{
    public sealed class ChangeImageRequestValidatorTests
    {
        [Fact]
        public void PlayList_ValidIntent_Passes()
        {
            var result = new ChangePlayListImageRequestValidator().Validate(new ChangePlayListImageRequest(Guid.NewGuid()));

            Assert.True(result.IsValid);
        }

        [Fact]
        public void PlayList_EmptyIntent_Fails()
        {
            var result = new ChangePlayListImageRequestValidator().Validate(new ChangePlayListImageRequest(Guid.Empty));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangePlayListImageRequest.ImageIntentId));
        }

        [Fact]
        public void Album_ValidIntent_Passes()
        {
            var result = new ChangeAlbumImageRequestValidator().Validate(new ChangeAlbumImageRequest(Guid.NewGuid()));

            Assert.True(result.IsValid);
        }

        [Fact]
        public void Album_EmptyIntent_Fails()
        {
            var result = new ChangeAlbumImageRequestValidator().Validate(new ChangeAlbumImageRequest(Guid.Empty));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangeAlbumImageRequest.ImageIntentId));
        }

        [Fact]
        public void Track_ValidIntent_Passes()
        {
            var result = new ChangeTrackImageRequestValidator().Validate(new ChangeTrackImageRequest(Guid.NewGuid()));

            Assert.True(result.IsValid);
        }

        [Fact]
        public void Track_EmptyIntent_Fails()
        {
            var result = new ChangeTrackImageRequestValidator().Validate(new ChangeTrackImageRequest(Guid.Empty));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangeTrackImageRequest.ImageIntentId));
        }
    }
}
