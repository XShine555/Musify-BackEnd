using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Musify.Application.Shared;

namespace Musify.Application.Configuration
{
    public abstract class PictureRoutes
    {
        [Required]
        public string UploadsFolder { get; set; } = "uploads";

        [Required]
        public string OriginalPicturesFolder { get; set; } = "OriginalPictures";

        [Required]
        public string SmallPicturesFolder { get; set; } = "SmallPictures";

        [Required]
        public string MediumPicturesFolder { get; set; } = "MediumPictures";

        [Required]
        public string LargePicturesFolder { get; set; } = "LargePictures";

        /// <summary>
        /// The folder of the kind of resource. Each class configures it with its own property, because the names of
        /// the existing settings differ: <c>ParentFolder</c> for tracks and <c>ParentFolders</c> for the rest.
        /// </summary>
        protected abstract string ResourceFolder { get; }

        public string SmallPicturesPath => StorageKey.Combine(ResourceFolder, SmallPicturesFolder);

        public string MediumPicturesPath => StorageKey.Combine(ResourceFolder, MediumPicturesFolder);

        public string LargePicturesPath => StorageKey.Combine(ResourceFolder, LargePicturesFolder);

        public string BuildOriginalPicturePath(long userId, string pictureName) =>
            BuildUploadPath(userId, OriginalPicturesFolder, pictureName);

        public string BuildSmallPicturePath(string pictureName) => StorageKey.Combine(SmallPicturesPath, pictureName);

        public string BuildMediumPicturePath(string pictureName) => StorageKey.Combine(MediumPicturesPath, pictureName);

        public string BuildLargePicturePath(string pictureName) => StorageKey.Combine(LargePicturesPath, pictureName);

        /// <summary>Where the client uploads a file, picture or audio, until a use case accepts it.</summary>
        public string BuildTemporaryUploadPath(string temporaryRootPrefix, long userId, string objectName) =>
            StorageKey.Combine(
                temporaryRootPrefix,
                userId.ToString(CultureInfo.InvariantCulture),
                ResourceFolder,
                objectName);

        public ImageSizes BuildImageSizes(PictureSizes sizes) => new ImageSizes(
            new ImageSize(SmallPicturesPath, sizes.SmallPictureWidth, sizes.SmallPictureHeight),
            new ImageSize(MediumPicturesPath, sizes.MediumPictureWidth, sizes.MediumPictureHeight),
            new ImageSize(LargePicturesPath, sizes.LargePictureWidth, sizes.LargePictureHeight));

        protected string BuildUploadPath(long userId, string folder, string objectName) =>
            StorageKey.Combine(
                UploadsFolder,
                userId.ToString(CultureInfo.InvariantCulture),
                ResourceFolder,
                folder,
                objectName);
    }
}
