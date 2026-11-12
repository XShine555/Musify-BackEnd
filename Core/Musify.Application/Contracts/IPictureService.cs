namespace Musify.Application.Contracts
{
    public interface IPictureService
    {
        /// <summary>
        /// Resizes synchronously. The caller owns both streams; the returned WebP stream starts at position zero.
        /// Cancellation is observed between native processing stages, which cannot be interrupted individually.
        /// </summary>
        Stream ResizePictureAsWebp(Stream pictureStream, int width, int height, CancellationToken cancellationToken);
    }
}
