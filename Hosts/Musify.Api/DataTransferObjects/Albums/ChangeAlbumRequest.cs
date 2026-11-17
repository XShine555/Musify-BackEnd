namespace Musify.Api.DataTransferObjects.Albums
{
    public record ChangeAlbumRequest(
        string Title,
        string? Description,
        int? ReleaseYear);
}
