using System.Text.RegularExpressions;
using FluentValidation;

namespace Musify.Api.Validators.Uploads
{
    public static partial class UploadRules
    {
        static readonly string[] _audioFileTypes =
            ["mp3", "m4a", "aac", "wav", "flac", "ogg", "oga", "opus", "wma", "aiff", "aif"];

        static readonly string[] _pictureFileTypes = ["jpg", "jpeg", "png", "webp"];

        [GeneratedRegex(@"\Aaudio/[a-z0-9][a-z0-9.+-]{0,63}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex AudioContentTypeRegex();

        [GeneratedRegex(@"\Aimage/[a-z0-9][a-z0-9.+-]{0,63}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex PictureContentTypeRegex();

        public static IRuleBuilderOptions<T, string> AudioFileType<T>(this IRuleBuilder<T, string> ruleBuilder) =>
            ruleBuilder.AllowedFileType(_audioFileTypes);

        public static IRuleBuilderOptions<T, string> PictureFileType<T>(this IRuleBuilder<T, string> ruleBuilder) =>
            ruleBuilder.AllowedFileType(_pictureFileTypes);

        public static IRuleBuilderOptions<T, string> AudioContentType<T>(this IRuleBuilder<T, string> ruleBuilder) =>
            ruleBuilder
                .NotEmpty()
                .Matches(AudioContentTypeRegex())
                .WithMessage("The content type must be an audio type.");

        public static IRuleBuilderOptions<T, string> PictureContentType<T>(this IRuleBuilder<T, string> ruleBuilder) =>
            ruleBuilder
                .NotEmpty()
                .Matches(PictureContentTypeRegex())
                .WithMessage("The content type must be an image type.");

        // The file type becomes part of the storage key and of the file name the worker gives to ffmpeg.
        // One leading dot is accepted, as the upload handlers remove it.
        static IRuleBuilderOptions<T, string> AllowedFileType<T>(
            this IRuleBuilder<T, string> ruleBuilder,
            string[] allowedFileTypes) =>
            ruleBuilder
                .NotEmpty()
                .Must(fileType => fileType != null
                    && allowedFileTypes.Contains(
                        fileType.StartsWith('.') ? fileType[1..] : fileType,
                        StringComparer.OrdinalIgnoreCase))
                .WithMessage($"The file type must be one of: {string.Join(", ", allowedFileTypes)}.");
    }
}
