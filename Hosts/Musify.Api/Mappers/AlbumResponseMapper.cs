using System.Globalization;
using Musify.Api.DataTransferObjects.Albums;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Application.Albums.Responses;
using Musify.Application.Shared;

namespace Musify.Api.Mappers
{
    public static class AlbumResponseMapper
    {
        public static AlbumResponse ToResponse(AlbumApplicationResponse value) => new AlbumResponse(
            value.Id, value.Title, value.Description, value.ReleaseYear,
            value.OwnerUserId.ToString(CultureInfo.InvariantCulture), value.OwnerName, value.TrackCount,
            value.SmallImageKeyName, value.MediumImageKeyName, value.LargeImageKeyName,
            value.CreatedAt, value.UpdatedAt, value.CoverTrackIds.ToArray());

        public static PageResponse<AlbumResponse> ToResponse(PaginatedResponse<AlbumApplicationResponse> value) =>
            PageResponse<AlbumResponse>.FromApplication(value, ToResponse);

        public static IReadOnlyList<AlbumResponse> ToResponse(IEnumerable<AlbumApplicationResponse> value) =>
            value.Select(ToResponse).ToArray();

        public static AlbumSearchResultsResponse ToSearchResponse(PaginatedResponse<AlbumApplicationResponse> value) =>
            new AlbumSearchResultsResponse(
                value.Items.Select(item => new AlbumSearchResultResponse(ToResponse(item))).ToArray(),
                value.PageNumber, value.PageSize, value.PageCount, value.TotalItemCount,
                value.HasPreviousPage, value.HasNextPage);
    }
}
