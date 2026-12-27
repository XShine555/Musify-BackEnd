using Mediator;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.Administration;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.Extensions;
using Musify.Api.Filters;
using Musify.Api.Mappers;
using Musify.Application.Administration;
using Musify.Application.Administration.Responses;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;

namespace Musify.Api.Endpoints
{
    static class AdminPlayListEndpoints
    {
        internal static void MapAdminPlayListEndpoints(this RouteGroupBuilder group)
        {
            group.MapGet("/playlists", GetAdminPlayLists)
                .WithName("GetAdminPlayLists")
                .WithSummary("Get Paginated PlayLists Of Every User, Private Ones Included.")
                .Produces<PageResponse<AdminPlayListResponse>>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("/playlists/{playlistId}/tracks", GetAdminPlayListTracks)
                .WithName("GetAdminPlayListTracks")
                .WithSummary("Get Every Track Of A PlayList In Order, Private Ones Included.")
                .Produces<AdminCollectionTracksResponse>()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPut("/playlists/{playlistId}", AdminChangePlayList)
                .WithName("AdminChangePlayList")
                .WithSummary("Change A PlayList Owner, Details And Tracks As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminChangePlayListRequest>>()
                .Produces<AdminPlayListResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPatch("/playlists/{playlistId}/image", AdminChangePlayListImage)
                .WithName("AdminChangePlayListImage")
                .WithSummary("Change The Picture Of A PlayList As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminChangeImageRequest>>()
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPut("/playlists/{playlistId}/featured", AdminFeaturePlayList)
                .WithName("AdminFeaturePlayList")
                .WithSummary("Choose Or Remove The PlayList Featured On Home.")
                .AddEndpointFilter<ValidationFilter<AdminFeaturePlayListRequest>>()
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/playlists/{playlistId}/deletion", AdminDeletePlayList)
                .WithName("AdminDeletePlayList")
                .WithSummary("Delete A PlayList As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminDeletionRequest>>()
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/playlists/{playlistId}/co-authors/{userId}/removal", AdminRemovePlayListCoAuthor)
                .WithName("AdminRemovePlayListCoAuthor")
                .WithSummary("Cancel An Invitation Or Remove A Co-Author Of A PlayList As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminDeletionRequest>>()
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);
        }

        static async Task<IResult> GetAdminPlayLists(
            IMediator mediator,
            string? search,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetAdminPlayListsQuery(search, pageNumber, pageSize), cancellationToken);
            return result switch
            {
                PaginatedResponse<AdminPlayListApplicationResponse> value =>
                    Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetAdminPlayListTracks(
            IMediator mediator,
            Guid playlistId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetAdminPlayListTracksQuery(playlistId), cancellationToken);
            return result switch
            {
                AdminCollectionTracksApplicationResponse value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminChangePlayList(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            AdminChangePlayListRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminChangePlayListCommand(
                    currentUser.RequiredId,
                    playlistId,
                    request.OwnerUserId,
                    request.Name,
                    request.Description,
                    request.Visibility,
                    request.TrackIds,
                    request.Reason),
                cancellationToken);
            return result switch
            {
                AdminPlayListApplicationResponse value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminChangePlayListImage(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            AdminChangeImageRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminChangePlayListImageCommand(currentUser.RequiredId, playlistId, request.ImageIntentId, request.Reason),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminFeaturePlayList(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            AdminFeaturePlayListRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminFeaturePlayListCommand(currentUser.RequiredId, playlistId, request.IsFeatured, request.Reason),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminDeletePlayList(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            AdminDeletionRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminDeletePlayListCommand(currentUser.RequiredId, playlistId, request.Reason),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminRemovePlayListCoAuthor(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            long userId,
            AdminDeletionRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminRemovePlayListCoAuthorCommand(currentUser.RequiredId, playlistId, userId, request.Reason),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }
    }
}
