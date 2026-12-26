using Microsoft.Extensions.Logging.Abstractions;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Services;
using SkiaSharp;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    public sealed class PictureDimensionsTests
    {
        static MemoryStream CreatePng(int width, int height)
        {
            using var picture = new SKBitmap(width, height);
            var stream = new MemoryStream();
            Assert.True(picture.Encode(stream, SKEncodedImageFormat.Png, quality: 100));
            stream.Position = 0;

            return stream;
        }

        [Theory]
        [InlineData(100, 100, true)]
        [InlineData(101, 100, false)]
        public void PictureWithMorePixelsThanTheMaximum_IsRejected(int width, int height, bool isAccepted)
        {
            using var source = CreatePng(width, height);
            var service = new PictureService(
                new PictureConfiguration { MaximumPixels = 100 * 100 },
                NullLogger<PictureService>.Instance);

            var exception = Record.Exception(() =>
            {
                using var resized = service.ResizePictureAsWebp(source, 50, 50, TestContext.Current.CancellationToken);
            });

            if (isAccepted)
                Assert.Null(exception);
            else
                Assert.Contains("exceeds 10000 pixels", Assert.IsType<InvalidDataException>(exception).Message);
        }

        [Fact]
        public void HugeHeader_IsRejectedBeforeItsPixelsAreRead()
        {
            // The header promises 30000 x 30000 pixels and the ones that follow are of a 1 x 1 picture.
            using var source = CreatePng(1, 1);
            var bytes = source.ToArray();
            const int headerOffset = 16;
            byte[] header = [0, 0, 0x75, 0x30, 0, 0, 0x75, 0x30, 8, 2, 0, 0, 0];
            byte[] checksum = [0xE9, 0x45, 0x6F, 0xED];
            header.CopyTo(bytes, headerOffset);
            checksum.CopyTo(bytes, headerOffset + header.Length);
            using var huge = new MemoryStream(bytes);

            var exception = Assert.Throws<InvalidDataException>(() =>
            {
                using var resized = new PictureService(new PictureConfiguration(), NullLogger<PictureService>.Instance)
                    .ResizePictureAsWebp(huge, 50, 50, TestContext.Current.CancellationToken);
            });

            Assert.Contains("30000x30000", exception.Message);
        }
    }
}
