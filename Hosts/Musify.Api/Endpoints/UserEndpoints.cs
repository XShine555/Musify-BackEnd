using Mediator;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.DataTransferObjects.Users;
using Musify.Api.Extensions;
using Musify.Api.Mappers;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Application.Users;

using UserApplicationResponse = Musify.Application.Users.Responses.UserApplicationResponse;
using UserProfileResult = Musify.Application.Users.Responses.UserProfileResponse;
using UserSummaryResult = Musify.Application.Users.Responses.UserSummaryResponse;

namespace Musify.Api.Endpoints
{
    public static class UserEndpoints
    {
        public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/users")
                .WithTags("Users");

            group.MapGet("/", GetUsers)
                .WithName("GetUsers")
                .WithSummary("Get Paginated Users.")
                .Produces<PageResponse<UserSummaryResponse>>()
                .ProducesValidationProblem();

            group.MapGet("/{id}", GetUserById)
                .WithName("GetUserById")
                .WithSummary("Get A User By Id.")
                .Produces<UserResponse>()
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/{id}/listening-history", GetListeningHistory)
                .WithName("GetListeningHistory")
                .WithSummary("Get The Listening History Of The Current User.")
                .RequireAuthorization()
                .Produces<IReadOnlyList<TrackResponse>>()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("/{id}/listening-stats", GetListeningStats)
                .WithName("GetListeningStats")
                .WithSummary("Get The Listening Stats Of The Current User For The Current Week And Streak.")
                .RequireAuthorization()
                .Produces<ListeningStatsResponse>()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("/{id}/last-listened-track", GetLastTrackListenedByUserId)
                .WithName("GetLastTrackListenedByUserId")
                .WithSummary("Get The Last Track The Current User Listened To.")
                .RequireAuthorization()
                .Produces<TrackResponse>()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/{id}/profile", GetUserProfile)
                .WithName("GetUserProfile")
                .WithSummary("Get A User'S Public Profile, Including Follower Counts.")
                .Produces<UserProfileResponse>()
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/{id}/followers", GetFollowers)
                .WithName("GetUserFollowers")
                .WithSummary("Get The Users Following A User. Visible To The User And To Mutual Followers.")
                .Produces<PageResponse<UserSummaryResponse>>()
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .ProducesValidationProblem();

            group.MapGet("/{id}/following", GetFollowing)
                .WithName("GetUserFollowing")
                .WithSummary("Get The Users A User Follows.")
                .Produces<PageResponse<UserSummaryResponse>>()
                .Produces(StatusCodes.Status404NotFound)
                .ProducesValidationProblem();

            group.MapGet("/{id}/is-following", IsFollowing)
                .WithName("IsFollowingUser")
                .WithSummary("Check Whether The Current User Follows Another User.")
                .RequireAuthorization()
                .Produces<bool>()
                .Produces(StatusCodes.Status401Unauthorized);

            group.MapPost("/{id}/follow", FollowUser)
                .WithName("FollowUser")
                .WithSummary("Follow A User.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound)
                .ProducesValidationProblem();

            group.MapDelete("/{id}/follow", UnfollowUser)
                .WithName("UnfollowUser")
                .WithSummary("Unfollow A User.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized);

            return app;
        }

        static async Task<IResult> GetUsers(
            IMediator mediator,
            CurrentUser currentUser,
            string? usernameSearch,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetUsersQuery(pageNumber, pageSize, usernameSearch, currentUser.Id), cancellationToken);
            return result switch
            {
                PaginatedResponse<UserSummaryResult> value => Results.Ok(UserResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetUserById(
            IMediator mediator,
            long id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetUserByIdQuery(id), cancellationToken);
            return result switch
            {
                UserApplicationResponse value => Results.Ok(UserResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetListeningHistory(
            IMediator mediator,
            CurrentUser currentUser,
            long id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetListeningHistoryQuery(currentUser.RequiredId, id), cancellationToken);
            return result switch
            {
                IReadOnlyList<TrackApplicationResponse> value => Results.Ok(TrackResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetListeningStats(
            IMediator mediator,
            CurrentUser currentUser,
            long id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetListeningStatsQuery(currentUser.RequiredId, id), cancellationToken);
            return result switch
            {
                ListeningStatsResponse value => Results.Ok(value),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetLastTrackListenedByUserId(
            IMediator mediator,
            CurrentUser currentUser,
            long id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetLastTrackListenedByUserIdQuery(currentUser.RequiredId, id), cancellationToken);
            return result switch
            {
                TrackApplicationResponse value => Results.Ok(TrackResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetUserProfile(
            IMediator mediator,
            CurrentUser currentUser,
            long id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetUserProfileQuery(id, currentUser.Id), cancellationToken);
            return result switch
            {
                UserProfileResult value => Results.Ok(UserResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetFollowers(
            IMediator mediator,
            CurrentUser currentUser,
            long id,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 20)
        {
            var result = await mediator.Send(new GetUserFollowersQuery(currentUser.Id, id, pageNumber, pageSize), cancellationToken);
            return result switch
            {
                PaginatedResponse<UserSummaryResult> value => Results.Ok(UserResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetFollowing(
            IMediator mediator,
            CurrentUser currentUser,
            long id,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 20)
        {
            var result = await mediator.Send(new GetUserFollowingQuery(currentUser.Id, id, pageNumber, pageSize), cancellationToken);
            return result switch
            {
                PaginatedResponse<UserSummaryResult> value => Results.Ok(UserResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<bool> IsFollowing(
            IMediator mediator,
            CurrentUser currentUser,
            long id,
            CancellationToken cancellationToken)
        {
            return await mediator.Send(new IsFollowingUserQuery(currentUser.RequiredId, id), cancellationToken);
        }

        static async Task<IResult> FollowUser(
            IMediator mediator,
            CurrentUser currentUser,
            long id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new FollowUserCommand(currentUser.RequiredId, id), cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> UnfollowUser(
            IMediator mediator,
            CurrentUser currentUser,
            long id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new UnfollowUserCommand(currentUser.RequiredId, id), cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
            };
        }
    }
}
