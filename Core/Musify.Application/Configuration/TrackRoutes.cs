using System.ComponentModel.DataAnnotations;
using Musify.Application.Shared;

namespace Musify.Application.Configuration
{
    public class TrackRoutes : PictureRoutes
    {
        [Required]
        public string ParentFolder { get; set; } = "Tracks";

        [Required]
        public string PresetOriginalPicture { get; set; } = "PresetOriginalPicture.webp";

        [Required]
        public string PresetSmallPicture { get; set; } = "PresetSmallPicture.webp";

        [Required]
        public string PresetMediumPicture { get; set; } = "PresetMediumPicture.webp";

        [Required]
        public string PresetLargePicture { get; set; } = "PresetLargePicture.webp";

        [Required]
        public string OriginalAudiosFolder { get; set; } = "OriginalAudios";

        [Required]
        public string ProcessedAudioFolder { get; set; } = "ProcessedAudios";

        protected override string ResourceFolder => ParentFolder;

        public string BuildOriginalAudioPath(long userId, string audioName) =>
            BuildUploadPath(userId, OriginalAudiosFolder, audioName);

        public string BuildProcessedAudioPath(string audioName) =>
            StorageKey.Combine(ParentFolder, ProcessedAudioFolder, audioName);
    }
}
