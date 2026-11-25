using System.Globalization;
using Musify.Api.DataTransferObjects.Notifications;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Application.Notifications.Responses;
using Musify.Application.Shared;

namespace Musify.Api.Mappers
{
    public static class NotificationResponseMapper
    {
        public static NotificationResponse ToResponse(NotificationApplicationResponse value) =>
            new NotificationResponse(
                value.Id,
                value.Type,
                value.ActorUserId.ToString(CultureInfo.InvariantCulture),
                value.ActorName,
                value.ResourceKind,
                value.ResourceId,
                value.ResourceName,
                value.CreatedAt,
                value.ReadAt);

        public static PageResponse<NotificationResponse> ToResponse(
            PaginatedResponse<NotificationApplicationResponse> value) =>
            PageResponse<NotificationResponse>.FromApplication(value, ToResponse);
    }
}
