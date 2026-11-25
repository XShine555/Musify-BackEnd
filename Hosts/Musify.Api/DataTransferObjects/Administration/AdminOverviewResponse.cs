namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminOverviewResponse(
        int TrackCount,
        int PlayListCount,
        int AlbumCount,
        IReadOnlyCollection<AdminActivityResponse> RecentActivity);
}
