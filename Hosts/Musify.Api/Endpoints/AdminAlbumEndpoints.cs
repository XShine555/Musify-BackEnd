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
    static class AdminAlbumEndpoints
    {
        internal static void MapAdminAlbumEndpoints(this RouteGroupBuilder group)
        {
            group.MapGet("/albums", GetAdminAlbums)
                .WithName("GetAdminAlbums")
                .WithSummary("Get Paginated Albums Of Every User.")
                .Produces<PageResponse<AdminAlbumResponse>>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("/albums/{albumId}/tracks", GetAdminAlbumTracks)
                .WithName("GetAdminAlbumTracks")
                .WithSummary("Get Every Track Of An Album In Order.")
                .Produces<AdminCollectionTracksResponse>()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPut("/albums/{albumId}", AdminChangeAlbum)
                .WithName("AdminChangeAlbum")
                .WithSummary("Change An Album Owner, Details And Tracks As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminChangeAlbumRequest>>()
                .Produces<AdminAlbumResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPatch("/albums/{albumId}/image", AdminChangeAlbumImage)
                .WithName("AdminChangeAlbumImage")
                .WithSummary("Change The Picture Of An Album As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminChangeImageRequest>>()
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/albums/{albumId}/deletion", AdminDeleteAlbum)
                .WithName("AdminDeleteAlbum")
                .WithSummary("Delete An Album As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminDeletionRequest>>()
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);
        }

        static async Task<IResult> GetAdminAlbums(
            IMediator mediator,
            string? search,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetAdminAlbumsQuery(search, pageNumber, pageSize), cancellationToken);
            return result switch
            {
                PaginatedResponse<AdminAlbumApplicationResponse> value =>
                    Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetAdminAlbumTracks(
            IMediator mediator,
            Guid albumId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetAdminAlbumTracksQuery(albumId), cancellationToken);
            return result switch
            {
                AdminCollectionTracksApplicationResponse value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminChangeAlbum(
            IMediator mediator,
            CurrentUser currentUser,
            Guid albumId,
            AdminChangeAlbumRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminChangeAlbumCommand(
                    currentUser.RequiredId,
                    albumId,
                    request.OwnerUserId,
                    request.Title,
                    request.Description,
                    request.ReleaseYear,
                    request.TrackIds,
                    request.Reason),
                cancellationToken);
            return result switch
            {
                AdminAlbumApplicationResponse value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminChangeAlbumImage(
            IMediator mediator,
            CurrentUser currentUser,
            Guid albumId,
            AdminChangeImageRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminChangeAlbumImageCommand(currentUser.RequiredId, albumId, request.ImageIntentId, request.Reason),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminDeleteAlbum(
            IMediator mediator,
            CurrentUser currentUser,
            Guid albumId,
            AdminDeletionRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminDeleteAlbumCommand(currentUser.RequiredId, albumId, request.Reason),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }
    }
}
