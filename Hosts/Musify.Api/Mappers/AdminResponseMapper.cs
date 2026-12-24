using System.Globalization;
using Musify.Api.DataTransferObjects.Administration;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Application.Administration.Responses;
using Musify.Application.Shared;

namespace Musify.Api.Mappers
{
    public static class AdminResponseMapper
    {
        public static AdminTrackResponse ToResponse(AdminTrackApplicationResponse value) => new AdminTrackResponse(
            value.Id, value.Title, value.OwnerUserId.ToString(CultureInfo.InvariantCulture), value.OwnerName,
            value.Tags.ToArray(), value.IsExplicit, value.Duration, value.AudioStatus, value.LifeCycleStatus, value.CreatedAt,
            value.UpdatedAt, CoAuthorResponseMapper.ToResponse(value.CoAuthors));

        public static AdminPlayListResponse ToResponse(AdminPlayListApplicationResponse value) =>
            new AdminPlayListResponse(
                value.Id, value.Name, value.Description, value.OwnerUserId.ToString(CultureInfo.InvariantCulture),
                value.OwnerName, value.Visibility, value.IsFeatured, value.TrackCount, value.LifeCycleStatus, value.CreatedAt,
                value.UpdatedAt, CoAuthorResponseMapper.ToResponse(value.CoAuthors));

        public static AdminAlbumResponse ToResponse(AdminAlbumApplicationResponse value) => new AdminAlbumResponse(
            value.Id, value.Title, value.Description, value.ReleaseYear,
            value.OwnerUserId.ToString(CultureInfo.InvariantCulture), value.OwnerName, value.TrackCount,
            value.LifeCycleStatus, value.CreatedAt, value.UpdatedAt);

        public static AdminCollectionTrackResponse ToResponse(AdminCollectionTrackApplicationResponse value) =>
            new AdminCollectionTrackResponse(
                value.Id, value.Title, value.OwnerUserId.ToString(CultureInfo.InvariantCulture), value.OwnerName,
                value.Duration);

        public static AdminCollectionTracksResponse ToResponse(AdminCollectionTracksApplicationResponse value) =>
            new AdminCollectionTracksResponse(value.Tracks.Select(ToResponse).ToArray());

        public static AdminUserResponse ToResponse(AdminUserApplicationResponse value) => new AdminUserResponse(
            value.Id.ToString(CultureInfo.InvariantCulture), value.Name, value.FirstName, value.SecondName,
            value.ProfilePictureUrl, value.Role, value.CreatedAt, value.UpdatedAt);

        public static AdminActivityResponse ToResponse(AdminActivityApplicationResponse value) =>
            new AdminActivityResponse(
                value.Id, value.ActorUserId.ToString(CultureInfo.InvariantCulture), value.ActorName,
                value.ResourceKind, value.ResourceId, value.ResourceName, value.Change, value.Reason,
                value.OccurredAt);

        public static AdminOverviewResponse ToResponse(AdminOverviewApplicationResponse value) =>
            new AdminOverviewResponse(
                value.TrackCount, value.PlayListCount, value.AlbumCount,
                value.RecentActivity.Select(ToResponse).ToArray());

        public static StorageUsageResponse ToResponse(StorageUsageApplicationResponse value) =>
            new StorageUsageResponse(
                value.CapacityBytes, value.UsedBytes, value.AudioBytes, value.ImageBytes, value.MetadataBytes,
                value.MeasuredAt, value.AudioFileCount, value.ImageFileCount, value.MetadataFileCount);

        public static PageResponse<AdminTrackResponse> ToResponse(
            PaginatedResponse<AdminTrackApplicationResponse> value) =>
            PageResponse<AdminTrackResponse>.FromApplication(value, ToResponse);

        public static PageResponse<AdminPlayListResponse> ToResponse(
            PaginatedResponse<AdminPlayListApplicationResponse> value) =>
            PageResponse<AdminPlayListResponse>.FromApplication(value, ToResponse);

        public static PageResponse<AdminAlbumResponse> ToResponse(
            PaginatedResponse<AdminAlbumApplicationResponse> value) =>
            PageResponse<AdminAlbumResponse>.FromApplication(value, ToResponse);

        public static PageResponse<AdminUserResponse> ToResponse(
            PaginatedResponse<AdminUserApplicationResponse> value) =>
            PageResponse<AdminUserResponse>.FromApplication(value, ToResponse);

        public static PageResponse<AdminActivityResponse> ToResponse(
            PaginatedResponse<AdminActivityApplicationResponse> value) =>
            PageResponse<AdminActivityResponse>.FromApplication(value, ToResponse);
    }
}
