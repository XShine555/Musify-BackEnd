using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using SkiaSharp;

namespace Musify.Infrastructure.Services
{
    public class PictureService(ILogger<PictureService> logger)
        : IPictureService
    {
        public async Task<Stream> ResizePictureAsWebpAsync(
            Stream pictureStream,
            int width,
            int height,
            CancellationToken cancellationToken)
        {
            try
            {
                logger.LogDebug("Resizing picture to {Width}x{Height}", width, height);
                var resizedPicture = await Task.Run(
                    () => ResizePicture(pictureStream, width, height, cancellationToken),
                    cancellationToken);

                logger.LogDebug(
                    "Picture resized to {Width}x{Height}, length: {Length}",
                    width,
                    height,
                    resizedPicture.Length);
                return resizedPicture;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to resize picture to {Width}x{Height}", width, height);
                throw;
            }
        }

        static MemoryStream ResizePicture(
            Stream pictureStream,
            int width,
            int height,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

            if (pictureStream.CanSeek && pictureStream.Position > 0)
                pictureStream.Position = 0;

            using var picture = SKBitmap.Decode(pictureStream)
                ?? throw new InvalidDataException("The picture could not be decoded.");

            cancellationToken.ThrowIfCancellationRequested();

            var scale = Math.Min((double)width / picture.Width, (double)height / picture.Height);
            var resizedWidth = Math.Max(1, (int)Math.Round(picture.Width * scale));
            var resizedHeight = Math.Max(1, (int)Math.Round(picture.Height * scale));
            var imageInfo = new SKImageInfo(resizedWidth, resizedHeight);

            using var resizedPicture = picture.Resize(
                imageInfo,
                new SKSamplingOptions(SKCubicResampler.Mitchell))
                ?? throw new InvalidOperationException("The picture could not be resized.");

            cancellationToken.ThrowIfCancellationRequested();

            var memoryStream = new MemoryStream();
            if (!resizedPicture.Encode(memoryStream, SKEncodedImageFormat.Webp, quality: 75))
            {
                memoryStream.Dispose();
                throw new InvalidOperationException("The picture could not be encoded as WebP.");
            }

            memoryStream.Position = 0;
            return memoryStream;
        }
    }
}
