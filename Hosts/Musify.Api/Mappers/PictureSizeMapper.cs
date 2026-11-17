using Musify.Domain.ValueObjects;

namespace Musify.Api.Mappers
{
    public static class PictureSizeMapper
    {
        // Unrecognized sizes keep the existing medium fallback for cover requests.
        public static PictureSize ToPictureSize(string? size) => size?.ToLowerInvariant() switch
        {
            "small" => PictureSize.Small,
            "large" => PictureSize.Large,
            _ => PictureSize.Medium
        };
    }
}
