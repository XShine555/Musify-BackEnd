namespace Musify.Api.DataTransferObjects.Albums
{
    public sealed record AlbumResponse(
        Guid Id,
        string Title,
        string? Description,
        int? ReleaseYear,
        string OwnerUserId,
        string OwnerName,
        int TrackCount,
        string? SmallImageKeyName,
        string? MediumImageKeyName,
        string? LargeImageKeyName,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        IReadOnlyList<Guid> CoverTrackIds);
}
