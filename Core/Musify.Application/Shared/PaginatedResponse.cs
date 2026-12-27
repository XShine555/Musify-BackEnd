using X.PagedList;

namespace Musify.Application.Shared
{
    public record PaginatedResponse<T>(
        IReadOnlyCollection<T> Items,
        int PageNumber,
        int PageSize,
        int PageCount,
        int TotalItemCount,
        bool HasNextPage,
        bool HasPreviousPage)
    {
        public static PaginatedResponse<T> FromPagedList(IPagedList<T> pagedList) =>
            FromPagedList(pagedList, item => item);

        public static PaginatedResponse<T> FromPagedList<TSource>(IPagedList<TSource> pagedList, Func<TSource, T> map)
        {
            return new PaginatedResponse<T>(
                pagedList.Select(map).ToArray(),
                pagedList.PageNumber,
                pagedList.PageSize,
                pagedList.PageCount,
                pagedList.TotalItemCount,
                pagedList.HasNextPage,
                pagedList.HasPreviousPage);
        }
    }
}
