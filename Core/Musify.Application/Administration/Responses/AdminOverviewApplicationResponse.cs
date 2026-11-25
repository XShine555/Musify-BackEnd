namespace Musify.Application.Administration.Responses
{
    public record AdminOverviewApplicationResponse(
        int TrackCount,
        int PlayListCount,
        int AlbumCount,
        IReadOnlyCollection<AdminActivityApplicationResponse> RecentActivity);
}
