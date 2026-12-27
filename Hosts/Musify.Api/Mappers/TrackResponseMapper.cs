using System.Globalization;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Application.Shared;
using Musify.Application.Tracks.Responses;

namespace Musify.Api.Mappers
{
    public static class TrackResponseMapper
    {
        public static TrackResponse ToResponse(TrackApplicationResponse value) => new TrackResponse(
            value.Id, value.Title, value.Artist, value.AudioStatus, value.Duration, value.ListensCount,
            value.CreatedAt, value.UpdatedAt, value.OwnerUserId.ToString(CultureInfo.InvariantCulture),
            value.Tags.ToArray(), value.IsExplicit, CoAuthorResponseMapper.ToResponse(value.CoAuthors), value.Role,
            value.Albums.Select(album => new TrackAlbumResponse(album.Id, album.Title)).ToArray());

        public static AddedTrackResponse ToResponse(AddedTrackApplicationResponse value)
        {
            var track = ToResponse(value.Track);

            return new AddedTrackResponse(
                track.Id, track.Title, track.Artist, track.AudioStatus, track.Duration, track.ListensCount,
                track.CreatedAt, track.UpdatedAt, track.OwnerUserId, track.Tags, track.IsExplicit,
                track.CoAuthors, track.Role, track.Albums, value.AddedAt);
        }

        public static PageResponse<AddedTrackResponse> ToResponse(
            PaginatedResponse<AddedTrackApplicationResponse> value) =>
            PageResponse<AddedTrackResponse>.FromApplication(value, ToResponse);

        public static PageResponse<TrackResponse> ToResponse(PaginatedResponse<TrackApplicationResponse> value) =>
            PageResponse<TrackResponse>.FromApplication(value, ToResponse);

        public static IReadOnlyList<TrackResponse> ToResponse(IEnumerable<TrackApplicationResponse> value) =>
            value.Select(ToResponse).ToArray();

        public static TrackSearchResultsResponse ToSearchResponse(PaginatedResponse<TrackApplicationResponse> value) =>
            new TrackSearchResultsResponse(
                value.Items.Select(item => new TrackSearchResultResponse(ToResponse(item))).ToArray(),
                value.PageNumber, value.PageSize, value.PageCount, value.TotalItemCount,
                value.HasPreviousPage, value.HasNextPage);
    }
}
