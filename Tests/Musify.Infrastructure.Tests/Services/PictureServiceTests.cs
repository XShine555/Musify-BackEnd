using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Services;
using NSubstitute;
using SkiaSharp;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    public sealed class PictureServiceTests
    {
        static PictureService CreateService(int quality = 75) =>
            new(new PictureConfiguration { WebpQuality = quality }, NullLogger<PictureService>.Instance);

        static MemoryStream CreateSourceImage(int width, int height)
        {
            using var image = new SKBitmap(width, height);
            image.Erase(SKColors.Red);
            var stream = new MemoryStream();
            Assert.True(image.Encode(stream, SKEncodedImageFormat.Png, quality: 100));
            stream.Position = 0;
            return stream;
        }

        [Fact]
        public void ResizePictureAsWebp_LargerThanTarget_ShrinksToFitWithinTheRequestedBox()
        {
            using var source = CreateSourceImage(800, 600);

            using var resized = CreateService().ResizePictureAsWebp(source, 200, 200, TestContext.Current.CancellationToken);

            using var result = SKBitmap.Decode(resized)
                ?? throw new InvalidOperationException("The resized picture could not be decoded.");
            Assert.InRange(result.Width, 1, 200);
            Assert.InRange(result.Height, 1, 200);
            Assert.True(result.Width == 200 || result.Height == 200, "expected the longer side to land exactly on the target box");
        }

        [Fact]
        public void ResizePictureAsWebp_UnreadablePicture_ThrowsAndLeavesTheErrorLogToTheCaller()
        {
            var logger = Substitute.For<ILogger<PictureService>>();
            var service = new PictureService(new PictureConfiguration(), logger);
            using var source = new MemoryStream("not a picture"u8.ToArray());

            Assert.Throws<InvalidDataException>(() =>
                service.ResizePictureAsWebp(source, 50, 50, TestContext.Current.CancellationToken));

            Assert.DoesNotContain(LogLevel.Error, logger.ReceivedCalls().Select(call => call.GetArguments()[0]));
        }

        [Fact]
        public void ResizePictureAsWebp_ReturnsAValidWebpStream()
        {
            using var source = CreateSourceImage(100, 100);

            using var resized = CreateService().ResizePictureAsWebp(source, 50, 50, TestContext.Current.CancellationToken);

            Assert.Equal(0, resized.Position);
            Assert.True(source.CanRead);
            using var codec = SKCodec.Create(resized)
                ?? throw new InvalidOperationException("The resized picture format could not be detected.");
            Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
        }

        [Fact]
        public void ResizePictureAsWebp_PreservesAspectRatio()
        {
            using var source = CreateSourceImage(400, 200);
            source.Position = source.Length;

            using var resized = CreateService().ResizePictureAsWebp(source, 100, 100, TestContext.Current.CancellationToken);

            using var result = SKBitmap.Decode(resized)
                ?? throw new InvalidOperationException("The resized picture could not be decoded.");
            Assert.Equal(100, result.Width);
            Assert.Equal(50, result.Height);
        }

        [Theory]
        [InlineData(0, 50)]
        [InlineData(-1, 50)]
        [InlineData(50, 0)]
        [InlineData(50, -1)]
        public void ResizePictureAsWebp_RejectsInvalidDimensions(int width, int height)
        {
            using var source = new MemoryStream();

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                CreateService().ResizePictureAsWebp(source, width, height, TestContext.Current.CancellationToken));
        }

        [Fact]
        public void ResizePictureAsWebp_RejectsUndecodableInput()
        {
            using var source = new MemoryStream([1, 2, 3]);

            Assert.Throws<InvalidDataException>(() =>
                CreateService().ResizePictureAsWebp(source, 50, 50, TestContext.Current.CancellationToken));

            Assert.True(source.CanRead);
        }

        [Fact]
        public void ResizePictureAsWebp_CanceledBeforeStart_DoesNotReadOrCloseInput()
        {
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            using var source = new MemoryStream([1, 2, 3]);
            source.Position = source.Length;

            var exception = Assert.Throws<OperationCanceledException>(() =>
                CreateService().ResizePictureAsWebp(source, 50, 50, cancellation.Token));

            Assert.Equal(cancellation.Token, exception.CancellationToken);
            Assert.Equal(source.Length, source.Position);
            Assert.True(source.CanRead);
        }

        [Fact]
        public void ResizePictureAsWebp_UsesConfiguredQuality()
        {
            using var image = new SKBitmap(128, 128);
            var random = new Random(42);
            for (var y = 0; y < image.Height; y++)
            {
                for (var x = 0; x < image.Width; x++)
                {
                    image.SetPixel(x, y, new SKColor(
                        (byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)));
                }
            }

            using var source = new MemoryStream();
            Assert.True(image.Encode(source, SKEncodedImageFormat.Png, quality: 100));

            using var lowQuality = CreateService(quality: 10).ResizePictureAsWebp(source, 128, 128, TestContext.Current.CancellationToken);
            using var highQuality = CreateService(quality: 90).ResizePictureAsWebp(source, 128, 128, TestContext.Current.CancellationToken);

            Assert.True(lowQuality.Length < highQuality.Length);
        }

        [Theory]
        [InlineData("0", 0)]
        [InlineData("100", 100)]
        [InlineData(null, 75)]
        public void PictureConfiguration_BindsQualityOrUsesDefault(string? value, int expected)
        {
            var values = new Dictionary<string, string?>();
            if (value != null)
                values["Picture:WebpQuality"] = value;

            var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
            var services = new ServiceCollection();
            services.AddPictureService(configuration);
            using var provider = services.BuildServiceProvider();

            Assert.Equal(expected, provider.GetRequiredService<PictureConfiguration>().WebpQuality);
        }

        [Theory]
        [InlineData("-1")]
        [InlineData("101")]
        public void PictureConfiguration_RejectsOutOfRangeQuality(string value)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["Picture:WebpQuality"] = value }).Build();
            var services = new ServiceCollection();
            services.AddPictureService(configuration);
            using var provider = services.BuildServiceProvider();

            Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<PictureConfiguration>());
        }
    }
}
