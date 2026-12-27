using MassTransit;
using Musify.Application.Events;
using Musify.Domain.ValueObjects;

namespace Musify.Infrastructure.MassTransit.Activities.Pictures
{
    /// <summary>The steps that changing the cover of an album and of a playlist have in common.</summary>
    static class CoverChange
    {
        public static CoverPictures CreatePictures(string originalKey, ResizedPictures resized) => new CoverPictures
        {
            OriginalName = Path.GetFileName(originalKey),
            OriginalKey = originalKey,
            SmallName = resized.SmallName,
            MediumName = resized.MediumName,
            LargeName = resized.LargeName
        };

        public static CoverPictures? RestorePictures(
            string? originalName,
            string? smallName,
            string? mediumName,
            string? largeName)
        {
            if (originalName == null || smallName == null || mediumName == null || largeName == null)
                return null;

            return new CoverPictures
            {
                OriginalName = originalName,
                SmallName = smallName,
                MediumName = mediumName,
                LargeName = largeName
            };
        }

        public static async Task PublishDeletionOfReplacedAsync(
            IPublishEndpoint publishEndpoint,
            UploadIntentPurpose purpose,
            long ownerUserId,
            CoverPictures? previous,
            CoverPictures current,
            CancellationToken cancellationToken)
        {
            // A creation stores the names of its picture before it is processed: nothing was replaced then.
            if (previous == null || previous.OriginalName == current.OriginalName)
                return;

            await publishEndpoint.Publish(
                new DeletePicturesEvent(
                    purpose,
                    ownerUserId,
                    previous.OriginalKey,
                    previous.OriginalName,
                    previous.SmallName,
                    previous.MediumName,
                    previous.LargeName),
                cancellationToken);
        }
    }
}
