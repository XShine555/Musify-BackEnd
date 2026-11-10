namespace Musify.Api.DataTransferObjects.Albums
{
    public sealed record AlbumSearchResultsResponse(
        IReadOnlyList<AlbumSearchResultResponse> Items,
        int PageNumber,
        int PageSize,
        int PageCount,
        int TotalItemCount,
        bool HasPreviousPage,
        bool HasNextPage);
}
