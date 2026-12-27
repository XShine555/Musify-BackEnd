using Musify.Application.Configuration;
using Musify.Application.Shared;
using Xunit;

namespace Musify.Application.Tests.Configuration
{
    public sealed class PictureRoutesTests
    {
        [Fact]
        public void BuildImageSizes_PairsEachFolderWithItsSize()
        {
            var routes = new AlbumRoutes { ParentFolders = "Records", SmallPicturesFolder = "S" };
            var sizes = new PictureSizes
            {
                SmallPictureWidth = 1,
                SmallPictureHeight = 2,
                MediumPictureWidth = 3,
                MediumPictureHeight = 4,
                LargePictureWidth = 5,
                LargePictureHeight = 6
            };

            var images = routes.BuildImageSizes(sizes);

            Assert.Equal(new ImageSize("Records/S", 1, 2), images.Small);
            Assert.Equal(new ImageSize("Records/MediumPictures", 3, 4), images.Medium);
            Assert.Equal(new ImageSize("Records/LargePictures", 5, 6), images.Large);
        }

        [Fact]
        public void TrackRoutes_KeepTheStoredKeys()
        {
            var routes = new TrackRoutes();

            Assert.Equal("uploads/7/Tracks/OriginalPictures/a.png", routes.BuildOriginalPicturePath(7, "a.png"));
            Assert.Equal("uploads/7/Tracks/OriginalAudios/a.mp3", routes.BuildOriginalAudioPath(7, "a.mp3"));
            Assert.Equal("Tracks/ProcessedAudios/folder", routes.BuildProcessedAudioPath("folder"));
            Assert.Equal("temporal/7/Tracks/a.mp3", routes.BuildTemporaryUploadPath("temporal", 7, "a.mp3"));
        }

        [Fact]
        public void PlayListRoutes_KeepTheStoredKeys()
        {
            var routes = new PlayListRoutes();

            Assert.Equal("PlayLists/SmallPictures/a.webp", routes.BuildSmallPicturePath("a.webp"));
            Assert.Equal("PlayLists/MediumPictures/a.webp", routes.BuildMediumPicturePath("a.webp"));
            Assert.Equal("PlayLists/LargePictures/a.webp", routes.BuildLargePicturePath("a.webp"));
        }
    }
}
