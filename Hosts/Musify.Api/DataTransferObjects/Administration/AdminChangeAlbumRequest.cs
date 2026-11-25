namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminChangeAlbumRequest(
        string Title,
        string? Description,
        int? ReleaseYear,
        IReadOnlyList<Guid> TrackIds,
        string Reason);
}
