using System.Globalization;
using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Application.PlayLists.Responses;
using Musify.Application.Shared;

namespace Musify.Api.Mappers
{
    public static class PlayListResponseMapper
    {
        public static PlayListResponse ToResponse(PlayListApplicationResponse value) => new PlayListResponse(
            value.Id, value.Name, value.Description, value.SmallImageKeyName, value.MediumImageKeyName,
            value.LargeImageKeyName, value.OwnerUserId.ToString(CultureInfo.InvariantCulture), value.OwnerName,
            value.Visibility, value.CreatedAt, value.UpdatedAt, value.TrackCount, value.CoverTrackIds.ToArray(),
            CoAuthorResponseMapper.ToResponse(value.CoAuthors), value.Role);

        public static FeaturedPlayListResponse ToResponse(FeaturedPlayListApplicationResponse value) =>
            new FeaturedPlayListResponse(
                ToResponse(value.PlayList),
                value.DurationSeconds,
                TrackResponseMapper.ToResponse(value.MostPlayedTracks));

        public static PageResponse<PlayListResponse> ToResponse(PaginatedResponse<PlayListApplicationResponse> value) =>
            PageResponse<PlayListResponse>.FromApplication(value, ToResponse);
    }
}
