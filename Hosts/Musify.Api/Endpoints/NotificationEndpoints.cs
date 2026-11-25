using Mediator;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.Notifications;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.Extensions;
using Musify.Api.Mappers;
using Musify.Application.Notifications;
using Musify.Application.Notifications.Responses;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;

namespace Musify.Api.Endpoints
{
    public static class NotificationEndpoints
    {
        public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/notifications")
                .WithTags("Notifications");

            group.MapGet("/", GetNotifications)
                .WithName("GetNotifications")
                .WithSummary("Get Your Paginated Notifications, Optionally Only The Unread Ones.")
                .RequireAuthorization()
                .Produces<PageResponse<NotificationResponse>>()
                .Produces(StatusCodes.Status401Unauthorized);

            group.MapGet("/unread-count", GetUnreadNotificationCount)
                .WithName("GetUnreadNotificationCount")
                .WithSummary("Get The Number Of Your Unread Notifications.")
                .RequireAuthorization()
                .Produces<UnreadNotificationCountApplicationResponse>()
                .Produces(StatusCodes.Status401Unauthorized);

            group.MapPost("/{notificationId}/read", MarkNotificationRead)
                .WithName("MarkNotificationRead")
                .WithSummary("Mark One Of Your Notifications As Read.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/read-all", MarkAllNotificationsRead)
                .WithName("MarkAllNotificationsRead")
                .WithSummary("Mark All Your Notifications As Read.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized);

            return app;
        }

        static async Task<IResult> GetNotifications(
            IMediator mediator,
            CurrentUser currentUser,
            CancellationToken cancellationToken,
            bool unreadOnly = false,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(
                new GetNotificationsQuery(currentUser.RequiredId, unreadOnly, pageNumber, pageSize),
                cancellationToken);
            return result switch
            {
                PaginatedResponse<NotificationApplicationResponse> value =>
                    Results.Ok(NotificationResponseMapper.ToResponse(value)),
            };
        }

        static async Task<IResult> GetUnreadNotificationCount(
            IMediator mediator,
            CurrentUser currentUser,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new GetUnreadNotificationCountQuery(currentUser.RequiredId),
                cancellationToken);
            return result switch
            {
                UnreadNotificationCountApplicationResponse value => Results.Ok(value),
            };
        }

        static async Task<IResult> MarkNotificationRead(
            IMediator mediator,
            CurrentUser currentUser,
            Guid notificationId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new MarkNotificationReadCommand(currentUser.RequiredId, notificationId),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> MarkAllNotificationsRead(
            IMediator mediator,
            CurrentUser currentUser,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new MarkAllNotificationsReadCommand(currentUser.RequiredId),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }
    }
}
