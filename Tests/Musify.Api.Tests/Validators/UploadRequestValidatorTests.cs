using Musify.Api.DataTransferObjects.Albums;
using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.Validators.Albums;
using Musify.Api.Validators.PlayLists;
using Musify.Api.Validators.Tracks;
using Xunit;

namespace Musify.Api.Tests.Validators
{
    public sealed class UploadRequestValidatorTests
    {
        static bool IsTrackUploadValid(string pictureType, string pictureContentType, string audioType, string audioContentType) =>
            new RequestTrackUploadUrlsRequestValidator()
                .Validate(new RequestTrackUploadUrlsRequest(pictureType, pictureContentType, audioType, audioContentType, null, null))
                .IsValid;

        // Every type the web and native clients send.
        [Theory]
        [InlineData("mp3", "audio/mpeg")]
        [InlineData("m4a", "audio/mp4")]
        [InlineData("aac", "audio/aac")]
        [InlineData("wav", "audio/wav")]
        [InlineData("flac", "audio/flac")]
        [InlineData("ogg", "audio/ogg")]
        [InlineData("oga", "audio/ogg")]
        [InlineData("opus", "audio/opus")]
        [InlineData("wma", "audio/x-ms-wma")]
        [InlineData("aiff", "audio/aiff")]
        [InlineData("aif", "audio/aiff")]
        [InlineData(".MP3", "audio/mpeg")]
        public void Track_SupportedAudio_Passes(string fileType, string contentType) =>
            Assert.True(IsTrackUploadValid("webp", "image/webp", fileType, contentType));

        [Theory]
        [InlineData("mp3\" -f null \"x", "audio/mpeg")]
        [InlineData("mp3 ", "audio/mpeg")]
        [InlineData("..mp3", "audio/mpeg")]
        [InlineData("m3u8", "audio/mpeg")]
        [InlineData("", "audio/mpeg")]
        [InlineData("mp3", "text/html")]
        [InlineData("mp3", "audio/mpeg\r\nx-header: 1")]
        [InlineData("mp3", "")]
        public void Track_UnsupportedAudio_Fails(string fileType, string contentType) =>
            Assert.False(IsTrackUploadValid("webp", "image/webp", fileType, contentType));

        [Theory]
        [InlineData("jpg", "image/jpeg", true)]
        [InlineData("jpeg", "image/jpeg", true)]
        [InlineData("png", "image/png", true)]
        [InlineData("webp", "image/webp", true)]
        [InlineData("svg", "image/svg+xml", false)]
        [InlineData("png\"", "image/png", false)]
        [InlineData("png", "audio/mpeg", false)]
        public void Picture_FileTypeAndContentType_AreChecked(string fileType, string contentType, bool isValid)
        {
            Assert.Equal(isValid, IsTrackUploadValid(fileType, contentType, "mp3", "audio/mpeg"));
            Assert.Equal(isValid, new RequestTrackPictureUploadRequestValidator()
                .Validate(new RequestTrackPictureUploadRequest(fileType, contentType, null)).IsValid);
            Assert.Equal(isValid, new RequestAlbumPictureUploadRequestValidator()
                .Validate(new RequestAlbumPictureUploadRequest(fileType, contentType, null)).IsValid);
            Assert.Equal(isValid, new RequestPlayListPictureUploadRequestValidator()
                .Validate(new RequestPlayListPictureUploadRequest(fileType, contentType, null)).IsValid);
        }

        [Theory]
        [InlineData(null, true)]
        [InlineData(1L, true)]
        [InlineData(0L, false)]
        [InlineData(-1L, false)]
        public void ExpectedSize_MustBePositiveWhenPresent(long? sizeBytes, bool isValid)
        {
            Assert.Equal(isValid, new RequestTrackUploadUrlsRequestValidator()
                .Validate(new RequestTrackUploadUrlsRequest("png", "image/png", "mp3", "audio/mpeg", sizeBytes, null)).IsValid);
            Assert.Equal(isValid, new RequestTrackUploadUrlsRequestValidator()
                .Validate(new RequestTrackUploadUrlsRequest("png", "image/png", "mp3", "audio/mpeg", null, sizeBytes)).IsValid);
            Assert.Equal(isValid, new RequestTrackPictureUploadRequestValidator()
                .Validate(new RequestTrackPictureUploadRequest("png", "image/png", sizeBytes)).IsValid);
            Assert.Equal(isValid, new RequestAlbumPictureUploadRequestValidator()
                .Validate(new RequestAlbumPictureUploadRequest("png", "image/png", sizeBytes)).IsValid);
            Assert.Equal(isValid, new RequestPlayListPictureUploadRequestValidator()
                .Validate(new RequestPlayListPictureUploadRequest("png", "image/png", sizeBytes)).IsValid);
        }
    }
}
