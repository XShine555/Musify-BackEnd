namespace Musify.Application.Shared
{
    /// <param name="IsPublic">Anyone can see the cover, so shared caches may keep it.</param>
    public record CoverLocation(string Bucket, string Key, string ContentType, bool IsPublic);
}
