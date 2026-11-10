namespace Musify.Api.DataTransferObjects.Tracks
{
    public sealed record TrackSearchResultsResponse(
        IReadOnlyList<TrackSearchResultResponse> Items,
        int PageNumber,
        int PageSize,
        int PageCount,
        int TotalItemCount,
        bool HasPreviousPage,
        bool HasNextPage);
}
