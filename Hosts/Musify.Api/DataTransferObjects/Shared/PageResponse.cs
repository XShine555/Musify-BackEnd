using Musify.Application.Shared;

namespace Musify.Api.DataTransferObjects.Shared
{
    public sealed record PageResponse<T>(
        IReadOnlyCollection<T> Items,
        int PageNumber,
        int PageSize,
        int PageCount,
        int TotalItemCount,
        bool HasNextPage,
        bool HasPreviousPage)
    {
        public static PageResponse<T> FromApplication<TSource>(PaginatedResponse<TSource> page, Func<TSource, T> map) =>
            new PageResponse<T>(
                page.Items.Select(map).ToArray(), page.PageNumber, page.PageSize, page.PageCount,
                page.TotalItemCount, page.HasNextPage, page.HasPreviousPage);
    }
}
