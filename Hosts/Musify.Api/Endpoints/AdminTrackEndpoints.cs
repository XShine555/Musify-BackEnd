using Mediator;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.Administration;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.Extensions;
using Musify.Api.Filters;
using Musify.Api.Mappers;
using Musify.Application.Administration;
using Musify.Application.Administration.Models;
using Musify.Application.Administration.Responses;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Api.Endpoints
{
    static class AdminTrackEndpoints
    {
        internal static void MapAdminTrackEndpoints(this RouteGroupBuilder group)
        {
            group.MapGet("/tracks", GetAdminTracks)
                .WithName("GetAdminTracks")
                .WithSummary("Get Paginated Tracks Of Every User, Optionally Filtered By Search Text And Owner.")
                .Produces<PageResponse<AdminTrackResponse>>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapPut("/tracks/{trackId}", AdminChangeTrack)
                .WithName("AdminChangeTrack")
                .WithSummary("Change A Track Owner, Title, Genres And Explicit Flag As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminChangeTrackRequest>>()
                .Produces<AdminTrackResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPatch("/tracks/{trackId}/image", AdminChangeTrackImage)
                .WithName("AdminChangeTrackImage")
                .WithSummary("Change The Picture Of A Track As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminChangeImageRequest>>()
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/tracks/{trackId}/deletion", AdminDeleteTrack)
                .WithName("AdminDeleteTrack")
                .WithSummary("Delete A Track As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminDeletionRequest>>()
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/tracks/{trackId}/co-authors/{userId}/removal", AdminRemoveTrackCoAuthor)
                .WithName("AdminRemoveTrackCoAuthor")
                .WithSummary("Cancel An Invitation Or Remove A Co-Author Of A Track As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminDeletionRequest>>()
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);
        }

        static async Task<IResult> GetAdminTracks(
            IMediator mediator,
            string? search,
            long[]? ownerUserId,
            Genre? genre,
            AdminTrackPublicationStatus? status,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(
                new GetAdminTracksQuery(search, ownerUserId, genre, status, pageNumber, pageSize),
                cancellationToken);
            return result switch
            {
                PaginatedResponse<AdminTrackApplicationResponse> value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminChangeTrack(
            IMediator mediator,
            CurrentUser currentUser,
            Guid trackId,
            AdminChangeTrackRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminChangeTrackCommand(
                    currentUser.RequiredId,
                    trackId,
                    request.OwnerUserId,
                    request.Title,
                    request.Tags,
                    request.IsExplicit,
                    request.Reason),
                cancellationToken);
            return result switch
            {
                AdminTrackApplicationResponse value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminChangeTrackImage(
            IMediator mediator,
            CurrentUser currentUser,
            Guid trackId,
            AdminChangeImageRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminChangeTrackImageCommand(currentUser.RequiredId, trackId, request.ImageIntentId, request.Reason),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminDeleteTrack(
            IMediator mediator,
            CurrentUser currentUser,
            Guid trackId,
            AdminDeletionRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminDeleteTrackCommand(currentUser.RequiredId, trackId, request.Reason),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AdminRemoveTrackCoAuthor(
            IMediator mediator,
            CurrentUser currentUser,
            Guid trackId,
            long userId,
            AdminDeletionRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AdminRemoveTrackCoAuthorCommand(currentUser.RequiredId, trackId, userId, request.Reason),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }
    }
}
