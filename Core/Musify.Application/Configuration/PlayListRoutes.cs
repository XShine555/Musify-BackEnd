using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Musify.Application.Shared;

namespace Musify.Application.Configuration
{
    public class PlayListRoutes
    {
        [Required]
        public string UploadsFolder { get; set; } = "uploads";

        [Required]
        public string ParentFolders { get; set; } = "PlayLists";

        [Required]
        public string OriginalPicturesFolder { get; set; } = "OriginalPictures";

        [Required]
        public string SmallPicturesFolder { get; set; } = "SmallPictures";

        [Required]
        public string MediumPicturesFolder { get; set; } = "MediumPictures";

        [Required]
        public string LargePicturesFolder { get; set; } = "LargePictures";

        public string SmallPicturesPath => StorageKey.Combine(ParentFolders, SmallPicturesFolder);

        public string MediumPicturesPath => StorageKey.Combine(ParentFolders, MediumPicturesFolder);

        public string LargePicturesPath => StorageKey.Combine(ParentFolders, LargePicturesFolder);

        public string OriginalPicturesPath => StorageKey.Combine(ParentFolders, OriginalPicturesFolder);

        public string BuildOriginalPicturePath(string pictureName) => StorageKey.Combine(ParentFolders, OriginalPicturesFolder, pictureName);

        public string BuildOriginalPicturePath(long userId, string pictureName) => StorageKey.Combine(UploadsFolder, userId.ToString(CultureInfo.InvariantCulture), ParentFolders, OriginalPicturesFolder, pictureName);

        public string BuildSmallPicturePath(string pictureName) => StorageKey.Combine(ParentFolders, SmallPicturesFolder, pictureName);

        public string BuildMediumPicturePath(string pictureName) => StorageKey.Combine(ParentFolders, MediumPicturesFolder, pictureName);

        public string BuildLargePicturePath(string pictureName) => StorageKey.Combine(ParentFolders, LargePicturesFolder, pictureName);

        public string BuildTempPicturePath(string tempRootPrefix, long userId, string objectName) =>
            StorageKey.Combine(tempRootPrefix, userId.ToString(CultureInfo.InvariantCulture), ParentFolders, objectName);
    }
}
