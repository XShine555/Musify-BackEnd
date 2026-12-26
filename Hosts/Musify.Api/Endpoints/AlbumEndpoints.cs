using Mediator;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.Albums;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.Extensions;
using Musify.Api.Filters;
using Musify.Api.Mappers;
using Musify.Application.Albums;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;

namespace Musify.Api.Endpoints
{
    public static class AlbumEndpoints
    {
        public static IEndpointRouteBuilder MapAlbumEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/albums")
                .WithTags("Albums");

            group.MapGet("/", GetAlbums)
                .WithName("GetAlbums")
                .WithSummary("Get Paginated Albums, Optionally Filtered By Title.")
                .Produces<AlbumSearchResultsResponse>()
                .ProducesValidationProblem();

            group.MapGet("/{id}", GetAlbumById)
                .WithName("GetAlbumById")
                .WithSummary("Get An Album By Id.")
                .Produces<AlbumResponse>()
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/users/{userId}", GetAlbumsByUserId)
                .WithName("GetAlbumsByUserId")
                .WithSummary("Get Paginated Albums For A User.")
                .Produces<PageResponse<AlbumResponse>>()
                .Produces(StatusCodes.Status404NotFound)
                .ProducesValidationProblem();

            group.MapGet("/recent", GetRecentlyListenedAlbums)
                .WithName("GetRecentlyListenedAlbums")
                .WithSummary("Get The Albums The Current User Listened To Most Recently.")
                .RequireAuthorization()
                .Produces<IReadOnlyList<AlbumResponse>>()
                .Produces(StatusCodes.Status401Unauthorized)
                .ProducesValidationProblem();

            group.MapGet("/{albumId}/tracks", GetAlbumTracks)
                .WithName("GetAlbumTracks")
                .WithSummary("Get The Tracks Of An Album Ordered By Track Number.")
                .Produces<PageResponse<TrackResponse>>()
                .Produces(StatusCodes.Status404NotFound)
                .ProducesValidationProblem();

            group.MapGet("/{id}/cover", GetAlbumCover)
                .WithName("GetAlbumCover")
                .WithSummary("Get An Album Cover Image.")
                .Produces(StatusCodes.Status200OK)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/upload-picture", RequestAlbumPictureUpload)
                .WithName("RequestAlbumPictureUpload")
                .WithSummary("Request A Pre-Signed URL To Upload An Album Picture.")
                .AddEndpointFilter<ValidationFilter<RequestAlbumPictureUploadRequest>>()
                .RequireAuthorization()
                .Produces<AlbumPictureUploadResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/", CreateAlbum)
                .WithName("CreateAlbum")
                .WithSummary("Create A New Album.")
                .AddEndpointFilter<ValidationFilter<CreateAlbumRequest>>()
                .RequireAuthorization()
                .Produces<AlbumResponse>(StatusCodes.Status201Created)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPut("/{albumId}", ChangeAlbum)
                .WithName("ChangeAlbum")
                .WithSummary("Change An Album.")
                .AddEndpointFilter<ValidationFilter<ChangeAlbumRequest>>()
                .RequireAuthorization()
                .Produces<AlbumResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPatch("/{albumId}/image", ChangeAlbumImage)
                .WithName("ChangeAlbumImage")
                .WithSummary("Change An Album Image.")
                .AddEndpointFilter<ValidationFilter<ChangeAlbumImageRequest>>()
                .RequireAuthorization()
                .Produces<AlbumResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapDelete("/{albumId}", DeleteAlbum)
                .WithName("DeleteAlbum")
                .WithSummary("Delete An Album.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/{albumId}/tracks/{trackId}", AddTrackToAlbum)
                .WithName("AddTrackToAlbum")
                .WithSummary("Add One Of Your Uploaded Tracks To An Album.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapDelete("/{albumId}/tracks/{trackId}", RemoveTrackFromAlbum)
                .WithName("RemoveTrackFromAlbum")
                .WithSummary("Remove A Track From An Album.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            return app;
        }

        static async Task<IResult> GetAlbums(
            IMediator mediator,
            string? title,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetAlbumsQuery(title, pageNumber, pageSize), cancellationToken);
            return result switch
            {
                AlbumsSearchResponse value => Results.Ok(AlbumResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetAlbumById(
            IMediator mediator,
            Guid id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetAlbumByIdQuery(id), cancellationToken);
            return result switch
            {
                AlbumApplicationResponse value => Results.Ok(AlbumResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetAlbumsByUserId(
            IMediator mediator,
            long userId,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetAlbumsByUserIdQuery(userId, pageNumber, pageSize), cancellationToken);
            return result switch
            {
                PaginatedResponse<AlbumApplicationResponse> value => Results.Ok(AlbumResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetRecentlyListenedAlbums(
            IMediator mediator,
            CurrentUser currentUser,
            CancellationToken cancellationToken,
            int limit = 12)
        {
            var result = await mediator.Send(new GetRecentlyListenedAlbumsQuery(currentUser.RequiredId, limit), cancellationToken);
            return result switch
            {
                IReadOnlyList<AlbumApplicationResponse> value => Results.Ok(AlbumResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetAlbumTracks(
            IMediator mediator,
            CurrentUser currentUser,
            Guid albumId,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 50)
        {
            var result = await mediator.Send(new GetAlbumTracksQuery(albumId, pageNumber, pageSize, currentUser.Id), cancellationToken);
            return result switch
            {
                PaginatedResponse<TrackApplicationResponse> value => Results.Ok(TrackResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetAlbumCover(
            IMediator mediator,
            IStorageService storageService,
            HttpResponse response,
            Guid id,
            CancellationToken cancellationToken,
            string size = "medium")
        {
            var result = await mediator.Send(new GetAlbumCoverQuery(id, PictureSizeMapper.ToPictureSize(size)), cancellationToken);
            return result switch
            {
                AlbumCoverLocation location => await StreamCoverAsync(storageService, response, location, cancellationToken),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> StreamCoverAsync(
            IStorageService storageService,
            HttpResponse response,
            AlbumCoverLocation location,
            CancellationToken cancellationToken)
        {
            var stream = await storageService.TryGetFileAsync(location.Bucket, location.Key, cancellationToken);
            if (stream == null)
                return Results.NotFound();

            response.Headers.CacheControl = "public, max-age=300";
            return Results.Stream(stream, location.ContentType);
        }

        static async Task<IResult> RequestAlbumPictureUpload(
            IMediator mediator,
            CurrentUser currentUser,
            RequestAlbumPictureUploadRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new RequestAlbumPictureUploadCommand(currentUser.RequiredId, request.FileType, request.ContentType, request.ExpectedSizeBytes),
                cancellationToken);

            return result switch
            {
                AlbumPictureUploadResponse value => Results.Ok(value),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> CreateAlbum(
            IMediator mediator,
            CurrentUser currentUser,
            CreateAlbumRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new CreateAlbumCommand(currentUser.RequiredId, request.Title, request.Description, request.ReleaseYear, request.PictureIntentId),
                cancellationToken);

            return result switch
            {
                AlbumApplicationResponse value => Results.Created($"/albums/{value.Id}", AlbumResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> ChangeAlbum(
            IMediator mediator,
            CurrentUser currentUser,
            Guid albumId,
            ChangeAlbumRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new ChangeAlbumCommand(currentUser.RequiredId, albumId, request.Title, request.Description, request.ReleaseYear),
                cancellationToken);

            return result switch
            {
                AlbumApplicationResponse value => Results.Ok(AlbumResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> ChangeAlbumImage(
            IMediator mediator,
            CurrentUser currentUser,
            Guid albumId,
            ChangeAlbumImageRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new ChangeAlbumImageCommand(currentUser.RequiredId, albumId, request.ImageIntentId),
                cancellationToken);

            return result switch
            {
                AlbumApplicationResponse value => Results.Ok(AlbumResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> DeleteAlbum(
            IMediator mediator,
            CurrentUser currentUser,
            Guid albumId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new DeleteAlbumCommand(currentUser.RequiredId, albumId), cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AddTrackToAlbum(
            IMediator mediator,
            CurrentUser currentUser,
            Guid albumId,
            Guid trackId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AddTrackToAlbumCommand(currentUser.RequiredId, albumId, trackId),
                cancellationToken);

            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> RemoveTrackFromAlbum(
            IMediator mediator,
            CurrentUser currentUser,
            Guid albumId,
            Guid trackId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new RemoveTrackFromAlbumCommand(currentUser.RequiredId, albumId, trackId),
                cancellationToken);

            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }
    }
}
