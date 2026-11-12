using Microsoft.Extensions.Logging.Abstractions;
using Musify.Infrastructure.Services;
using SkiaSharp;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    public sealed class PictureServiceTests
    {
        private static PictureService CreateService() => new(NullLogger<PictureService>.Instance);

        private static MemoryStream CreateSourceImage(int width, int height)
        {
            using var image = new SKBitmap(width, height);
            image.Erase(SKColors.Red);
            var stream = new MemoryStream();
            Assert.True(image.Encode(stream, SKEncodedImageFormat.Png, quality: 100));
            stream.Position = 0;
            return stream;
        }

        [Fact]
        public async Task ResizePictureAsWebpAsync_LargerThanTarget_ShrinksToFitWithinTheRequestedBox()
        {
            using var source = CreateSourceImage(800, 600);

            await using var resized = await CreateService().ResizePictureAsWebpAsync(source, 200, 200, TestContext.Current.CancellationToken);

            using var result = SKBitmap.Decode(resized)
                ?? throw new InvalidOperationException("The resized picture could not be decoded.");
            Assert.InRange(result.Width, 1, 200);
            Assert.InRange(result.Height, 1, 200);
            Assert.True(result.Width == 200 || result.Height == 200, "expected the longer side to land exactly on the target box");
        }

        [Fact]
        public async Task ResizePictureAsWebpAsync_ReturnsAValidWebpStream()
        {
            using var source = CreateSourceImage(100, 100);

            await using var resized = await CreateService().ResizePictureAsWebpAsync(source, 50, 50, TestContext.Current.CancellationToken);

            resized.Position = 0;
            using var codec = SKCodec.Create(resized)
                ?? throw new InvalidOperationException("The resized picture format could not be detected.");
            Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
        }

        [Fact]
        public async Task ResizePictureAsWebpAsync_PreservesAspectRatio()
        {
            using var source = CreateSourceImage(400, 200);

            await using var resized = await CreateService().ResizePictureAsWebpAsync(source, 100, 100, TestContext.Current.CancellationToken);

            using var result = SKBitmap.Decode(resized)
                ?? throw new InvalidOperationException("The resized picture could not be decoded.");
            Assert.Equal(100, result.Width);
            Assert.Equal(50, result.Height);
        }
    }
}
