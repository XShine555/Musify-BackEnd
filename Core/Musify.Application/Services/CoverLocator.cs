using MimeMapping;
using Musify.Application.Configuration;
using Musify.Application.Shared;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Services
{
    public class CoverLocator(ApplicationStorageConfiguration storageConfiguration)
    {
        /// <summary>Returns where the size is stored, or null when the resource does not have it.</summary>
        public CoverLocation? Find(PictureRoutes routes, CoverNames names, PictureSize size, bool isPublic)
        {
            var (folder, name) = size switch
            {
                PictureSize.Small => (routes.SmallPicturesPath, names.Small),
                PictureSize.Medium => (routes.MediumPicturesPath, names.Medium),
                PictureSize.Large => (routes.LargePicturesPath, names.Large),
                _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unsupported picture size.")
            };

            if (string.IsNullOrEmpty(name))
                return null;

            return new CoverLocation(
                storageConfiguration.Bucket,
                StorageKey.Combine(folder, name),
                MimeUtility.GetMimeMapping(name),
                isPublic);
        }
    }
}
