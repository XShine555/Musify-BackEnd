using Mediator;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.Extensions;
using Musify.Api.Filters;
using Musify.Api.Mappers;
using Musify.Application.Contracts;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;

namespace Musify.Api.Endpoints
{
    public static class PlayListEndpoints
    {
        public static IEndpointRouteBuilder MapPlayListEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/playlists")
                .WithTags("PlayLists");

            group.MapGet("/", GetPlayLists)
                .WithName("GetPlayLists")
                .WithSummary("Get Paginated PlayLists.")
                .Produces<PaginatedResponse<PlayListApplicationResponse>>();

            group.MapGet("/{id}", GetPlayListById)
                .WithName("GetPlayListById")
                .WithSummary("Get A PlayList By Id.")
                .Produces<PlayListApplicationResponse>()
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/users/{userId}", GetPlayListsByUserId)
                .WithName("GetPlayListsByUserId")
                .WithSummary("Get Paginated PlayLists For A User.")
                .Produces<PaginatedResponse<PlayListApplicationResponse>>();

            group.MapGet("/{playlistId}/tracks", GetPlayListTracks)
                .WithName("GetPlayListTracks")
                .WithSummary("Get Paginated Tracks Of A PlayList.")
                .Produces<PageResponse<TrackResponse>>()
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/{id}/cover", GetPlayListCover)
                .WithName("GetPlayListCover")
                .WithSummary("Get A PlayList Cover Image.")
                .Produces(StatusCodes.Status200OK)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/", CreatePlayList)
                .WithName("CreatePlayList")
                .WithSummary("Create A New PlayList.")
                .AddEndpointFilter<ValidationFilter<CreatePlayListRequest>>()
                .RequireAuthorization()
                .Produces<PlayListApplicationResponse>(StatusCodes.Status201Created)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPut("/{playlistId}", ChangePlayList)
                .WithName("ChangePlayList")
                .WithSummary("Change A PlayList.")
                .AddEndpointFilter<ValidationFilter<ChangePlayListRequest>>()
                .RequireAuthorization()
                .Produces<PlayListApplicationResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPatch("/{playlistId}/image", ChangePlayListImage)
                .WithName("ChangePlayListImage")
                .WithSummary("Change A PlayList Image.")
                .AddEndpointFilter<ValidationFilter<ChangePlayListImageRequest>>()
                .RequireAuthorization()
                .Produces<PlayListApplicationResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapDelete("/{playlistId}", DeletePlayList)
                .WithName("DeletePlayList")
                .WithSummary("Delete A PlayList.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/upload-picture", RequestPlayListPictureUpload)
                .WithName("RequestPlayListPictureUpload")
                .WithSummary("Request A Pre-Signed URL To Upload A PlayList Picture.")
                .AddEndpointFilter<ValidationFilter<RequestPlayListPictureUploadRequest>>()
                .RequireAuthorization()
                .Produces<PlayListPictureUploadResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/{playlistId}/tracks", AddPlayListTrack)
                .WithName("AddPlayListTrack")
                .WithSummary("Add One Of Your Tracks To A PlayList.")
                .RequireAuthorization()
                .Produces<TrackResponse>(StatusCodes.Status201Created)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapDelete("/{playlistId}/tracks/{trackId}", RemoveTrackFromPlayList)
                .WithName("RemoveTrackFromPlayList")
                .WithSummary("Remove A Track From A PlayList.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            return app;
        }

        static async Task<IResult> GetPlayLists(
            IMediator mediator,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetPlayListsQuery(pageNumber, pageSize), cancellationToken);
            return result switch
            {
                PaginatedResponse<PlayListApplicationResponse> value => Results.Ok(value),
            };
        }

        static async Task<IResult> GetPlayListById(
            IMediator mediator,
            CurrentUser currentUser,
            Guid id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetPlayListByIdQuery(id, currentUser.Id), cancellationToken);
            return result switch
            {
                PlayListApplicationResponse value => Results.Ok(value),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetPlayListsByUserId(
            IMediator mediator,
            CurrentUser currentUser,
            long userId,
            string? name,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10,
            bool onlyPublic = false)
        {
            var isOwner = currentUser.Id == userId;
            var effectiveOnlyPublic = onlyPublic || !isOwner;
            var result = await mediator.Send(new GetPlayListsByUserIdQuery(userId, name, pageNumber, pageSize, OnlyPublic: effectiveOnlyPublic), cancellationToken);
            return result switch
            {
                PaginatedResponse<PlayListApplicationResponse> value => Results.Ok(value),
            };
        }

        static async Task<IResult> GetPlayListTracks(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetPlayListTracksQuery(playlistId, pageNumber, pageSize, currentUser.Id), cancellationToken);
            return result switch
            {
                PaginatedResponse<TrackApplicationResponse> value => Results.Ok(TrackResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetPlayListCover(
            IMediator mediator,
            IStorageService storageService,
            CurrentUser currentUser,
            HttpResponse response,
            Guid id,
            CancellationToken cancellationToken,
            string size = "medium")
        {
            var result = await mediator.Send(new GetPlayListCoverQuery(id, PictureSizeMapper.ToPictureSize(size), currentUser.Id), cancellationToken);
            return result switch
            {
                PlayListCoverLocation location => await StreamCoverAsync(storageService, response, location, cancellationToken),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> StreamCoverAsync(
            IStorageService storageService,
            HttpResponse response,
            PlayListCoverLocation location,
            CancellationToken cancellationToken)
        {
            var stream = await storageService.TryGetFileAsync(location.Bucket, location.Key, cancellationToken);
            if (stream == null)
                return Results.NotFound();

            response.Headers.CacheControl = location.IsPublic ? "public, max-age=300" : "private, max-age=300";
            return Results.Stream(stream, location.ContentType);
        }

        static async Task<IResult> CreatePlayList(
            IMediator mediator,
            CurrentUser currentUser,
            CreatePlayListRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new CreatePlayListCommand(currentUser.RequiredId, request.Name, request.Description, request.PictureIntentId, request.Visibility),
                cancellationToken);

            return result switch
            {
                PlayListApplicationResponse value => Results.Created($"/playlists/{value.Id}", value),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> ChangePlayList(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            ChangePlayListRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new ChangePlayListCommand(currentUser.RequiredId, playlistId, request.Name, request.Description, request.Visibility),
                cancellationToken);

            return result switch
            {
                PlayListApplicationResponse value => Results.Ok(value),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> ChangePlayListImage(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            ChangePlayListImageRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new ChangePlayListImageCommand(currentUser.RequiredId, playlistId, request.ImageIntentId),
                cancellationToken);

            return result switch
            {
                PlayListApplicationResponse value => Results.Ok(value),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> DeletePlayList(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new DeletePlayListCommand(currentUser.RequiredId, playlistId), cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> RequestPlayListPictureUpload(
            IMediator mediator,
            CurrentUser currentUser,
            RequestPlayListPictureUploadRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new RequestPlayListPictureUploadCommand(currentUser.RequiredId, request.FileType, request.ContentType, request.ExpectedSizeBytes),
                cancellationToken);

            return result switch
            {
                PlayListPictureUploadResponse value => Results.Ok(value),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AddPlayListTrack(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            AddPlayListTrackRequest request,
            CancellationToken cancellationToken)
        {
            var addResult = await mediator.Send(
                new AddTrackToPlayListCommand(currentUser.RequiredId, playlistId, request.TrackId),
                cancellationToken);
            if (addResult is IAppError addError)
                return addError.ToHttpResult();

            var trackResult = await mediator.Send(new GetTrackByIdQuery(request.TrackId), cancellationToken);
            return trackResult switch
            {
                TrackApplicationResponse track => Results.Created($"/tracks/{track.Id}", TrackResponseMapper.ToResponse(track)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> RemoveTrackFromPlayList(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            Guid trackId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new RemoveTrackFromPlayListCommand(currentUser.RequiredId, playlistId, trackId),
                cancellationToken);

            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }
    }
}
