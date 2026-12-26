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
    public static class AdminEndpoints
    {
        public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/admin")
                .WithTags("Administration")
                .RequireAuthorization(AuthorizationPolicies.Administrator);

            group.MapGet("/overview", GetAdminOverview)
                .WithName("GetAdminOverview")
                .WithSummary("Get Content Totals And The Most Recent Administration Activity.")
                .Produces<AdminOverviewResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("/tracks", GetAdminTracks)
                .WithName("GetAdminTracks")
                .WithSummary("Get Paginated Tracks Of Every User, Optionally Filtered By Search Text And Owner.")
                .Produces<PageResponse<AdminTrackResponse>>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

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

            group.MapGet("/users", GetAdminUsers)
                .WithName("GetAdminUsers")
                .WithSummary("Get Paginated Users With Their Roles.")
                .Produces<PageResponse<AdminUserResponse>>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("/activity", GetAdminActivity)
                .WithName("GetAdminActivity")
                .WithSummary("Get The Paginated Administration Activity Log.")
                .Produces<PageResponse<AdminActivityResponse>>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden);

            group.MapGet("/storage", GetStorageUsage)
                .WithName("GetStorageUsage")
                .WithSummary("Get The Latest Storage Usage Measurement.")
                .Produces<StorageUsageResponse>()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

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

            group.MapPost("/albums/{albumId}/deletion", AdminDeleteAlbum)
                .WithName("AdminDeleteAlbum")
                .WithSummary("Delete An Album As An Administrator.")
                .AddEndpointFilter<ValidationFilter<AdminDeletionRequest>>()
                .Produces(StatusCodes.Status204NoContent)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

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

            return app;
        }

        static async Task<IResult> GetAdminOverview(
            IMediator mediator,
            CancellationToken cancellationToken,
            int recentActivityCount = 10)
        {
            var result = await mediator.Send(new GetAdminOverviewQuery(recentActivityCount), cancellationToken);
            return result switch
            {
                AdminOverviewApplicationResponse value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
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

        static async Task<IResult> GetAdminUsers(
            IMediator mediator,
            string? search,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetAdminUsersQuery(search, pageNumber, pageSize), cancellationToken);
            return result switch
            {
                PaginatedResponse<AdminUserApplicationResponse> value => Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetAdminActivity(
            IMediator mediator,
            string? search,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetAdminActivityQuery(search, pageNumber, pageSize), cancellationToken);
            return result switch
            {
                PaginatedResponse<AdminActivityApplicationResponse> value =>
                    Results.Ok(AdminResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetStorageUsage(
            IMediator mediator,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetStorageUsageQuery(), cancellationToken);
            return result switch
            {
                StorageUsageApplicationResponse value => Results.Ok(AdminResponseMapper.ToResponse(value)),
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
