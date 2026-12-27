namespace Musify.Application.Shared
{
    /// <summary>The stored file name of each size of a cover. A name is null while the picture is not processed.</summary>
    public record CoverNames(string? Small, string? Medium, string? Large);
}
