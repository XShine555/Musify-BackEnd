using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Infrastructure.Configuration;
using SkiaSharp;

namespace Musify.Infrastructure.Services
{
    public class PictureService(PictureConfiguration configuration, ILogger<PictureService> logger)
        : IPictureService
    {
        public Stream ResizePictureAsWebp(
            Stream pictureStream,
            int width,
            int height,
            CancellationToken cancellationToken)
        {
            try
            {
                logger.LogDebug("Resizing picture to {Width}x{Height}", width, height);
                var resizedPicture = ResizePicture(pictureStream, width, height, cancellationToken);

                logger.LogDebug(
                    "Picture resized to {Width}x{Height}, length: {Length}",
                    width,
                    height,
                    resizedPicture.Length);
                return resizedPicture;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to resize picture to {Width}x{Height}", width, height);
                throw;
            }
        }

        MemoryStream ResizePicture(
            Stream pictureStream,
            int width,
            int height,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(pictureStream);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

            if (pictureStream.CanSeek && pictureStream.Position > 0)
                pictureStream.Position = 0;

            using var managedStream = new SKManagedStream(pictureStream, disposeManagedStream: false);
            using var codec = SKCodec.Create(managedStream)
                ?? throw new InvalidDataException("The picture could not be decoded.");

            // Checked before decoding: a small file can hold a picture that does not fit in memory.
            if ((long)codec.Info.Width * codec.Info.Height > configuration.MaximumPixels)
            {
                throw new InvalidDataException(
                    $"The picture of {codec.Info.Width}x{codec.Info.Height} exceeds {configuration.MaximumPixels} pixels.");
            }

            using var picture = SKBitmap.Decode(codec)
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
            try
            {
                if (!resizedPicture.Encode(memoryStream, SKEncodedImageFormat.Webp, configuration.WebpQuality))
                {
                    throw new InvalidOperationException("The picture could not be encoded as WebP.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                memoryStream.Position = 0;
                return memoryStream;
            }
            catch
            {
                memoryStream.Dispose();
                throw;
            }
        }
    }
}
