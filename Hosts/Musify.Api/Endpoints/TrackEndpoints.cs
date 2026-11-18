using Mediator;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.Extensions;
using Musify.Api.Filters;
using Musify.Api.Mappers;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;

namespace Musify.Api.Endpoints
{
    public static class TrackEndpoints
    {
        public static IEndpointRouteBuilder MapTrackEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/tracks")
                .WithTags("Tracks");

            group.MapGet("/", GetTracks)
                .WithName("GetTracks")
                .WithSummary("Get Paginated Tracks, Optionally Filtered By Name And Genre.")
                .Produces<TrackSearchResultsResponse>()
                .ProducesValidationProblem();

            group.MapGet("/{id}", GetTrackById)
                .WithName("GetTrackById")
                .WithSummary("Get A Track By Id.")
                .Produces<TrackResponse>()
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/{id}/cover", GetTrackCover)
                .WithName("GetTrackCover")
                .WithSummary("Get A Track Cover Image.")
                .Produces(StatusCodes.Status200OK)
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/{id}/stream", GetTrackStream)
                .WithName("GetTrackStream")
                .WithSummary("Get A Streaming Manifest URL And Ticket For A Track. Works Anonymously When The PlayBack Configuration Allows It.")
                .Produces<TrackStreamResponse>()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPut("/listens/{listenId}/progress", RecordListeningProgress)
                .WithName("RecordListeningProgress")
                .WithSummary("Report The Total Seconds Actually Played For A Listen Started By The Stream Endpoint.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/users/{userId}", GetTracksByUserId)
                .WithName("GetTracksByUserId")
                .WithSummary("Get Paginated Tracks For A User.")
                .Produces<PageResponse<TrackResponse>>();

            group.MapPost("/", CreateTrack)
                .WithName("CreateTrack")
                .WithSummary("Create A New Track.")
                .AddEndpointFilter<ValidationFilter<CreateTrackRequest>>()
                .RequireAuthorization()
                .Produces<TrackResponse>(StatusCodes.Status201Created)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapDelete("/{trackId}", DeleteTrack)
                .WithName("DeleteTrack")
                .WithSummary("Delete A Track.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/upload-urls", RequestTrackUploadUrls)
                .WithName("RequestTrackUploadUrls")
                .WithSummary("Request Pre-Signed URLs To Upload Track Picture And Audio.")
                .AddEndpointFilter<ValidationFilter<RequestTrackUploadUrlsRequest>>()
                .RequireAuthorization()
                .Produces<TrackUploadUrlsResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/upload-picture", RequestTrackPictureUpload)
                .WithName("RequestTrackPictureUpload")
                .WithSummary("Request A Pre-Signed URL To Upload A Track Picture.")
                .AddEndpointFilter<ValidationFilter<RequestTrackPictureUploadRequest>>()
                .RequireAuthorization()
                .Produces<TrackPictureUploadResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPut("/{trackId}", ChangeTrack)
                .WithName("ChangeTrack")
                .WithSummary("Change A Track Title And Genres.")
                .AddEndpointFilter<ValidationFilter<ChangeTrackRequest>>()
                .RequireAuthorization()
                .Produces<TrackResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPatch("/{trackId}/image", ChangeTrackImage)
                .WithName("ChangeTrackImage")
                .WithSummary("Change A Track Image.")
                .AddEndpointFilter<ValidationFilter<ChangeTrackImageRequest>>()
                .RequireAuthorization()
                .Produces<TrackResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            return app;
        }

        static async Task<IResult> GetTracks(
            IMediator mediator,
            string? name,
            string? genre,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            Genre? parsedGenre = null;
            if (!string.IsNullOrWhiteSpace(genre))
            {
                if (!Enum.TryParse<Genre>(genre, ignoreCase: true, out var value) || !Enum.IsDefined(value))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        [nameof(genre)] = [$"'{genre}' is not a valid genre."]
                    });
                }

                parsedGenre = value;
            }

            var result = await mediator.Send(new GetTracksQuery(name, pageNumber, pageSize, parsedGenre), cancellationToken);
            return result.ToHttpResult(TrackResponseMapper.ToResponse);
        }

        static async Task<IResult> GetTrackById(
            IMediator mediator,
            Guid id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetTrackByIdQuery(id), cancellationToken);
            return result.ToHttpResult(TrackResponseMapper.ToResponse);
        }

        static async Task<IResult> GetTrackCover(
            IMediator mediator,
            IStorageService storageService,
            HttpResponse response,
            Guid id,
            CancellationToken cancellationToken,
            string size = "medium")
        {
            var result = await mediator.Send(new GetTrackCoverQuery(id, PictureSizeMapper.ToPictureSize(size)), cancellationToken);
            if (result.IsError)
                return Results.NotFound();

            var location = result.Value;
            var stream = await storageService.TryGetFileAsync(location.Bucket, location.Key, cancellationToken);
            if (stream == null)
                return Results.NotFound();

            response.Headers.CacheControl = "public, max-age=300";
            return Results.Stream(stream, location.ContentType);
        }

        static async Task<IResult> GetTrackStream(
            IMediator mediator,
            CurrentUser currentUser,
            Guid id,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetTrackStreamQuery(id, currentUser.Id), cancellationToken);
            return result.ToHttpResult();
        }

        static async Task<IResult> RecordListeningProgress(
            IMediator mediator,
            CurrentUser currentUser,
            Guid listenId,
            RecordListeningProgressRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new RecordListeningProgressCommand(currentUser.RequiredId, listenId, request.PlayedSeconds),
                cancellationToken);
            return result.ToHttpResult();
        }

        static async Task<IResult> GetTracksByUserId(
            IMediator mediator,
            CurrentUser currentUser,
            long userId,
            string? name,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetTracksByUserIdQuery(userId, name, pageNumber, pageSize, currentUser.Id), cancellationToken);
            return result.ToHttpResult(TrackResponseMapper.ToResponse);
        }

        static async Task<IResult> CreateTrack(
            IMediator mediator,
            CurrentUser currentUser,
            CreateTrackRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new CreateTrackCommand(currentUser.RequiredId, request.Title, request.PictureIntentId, request.AudioIntentId, request.Tags, IsExplicit: request.IsExplicit),
                cancellationToken);

            return result.ToCreatedResult(TrackResponseMapper.ToResponse, track => $"/tracks/{track.Id}");
        }

        static async Task<IResult> DeleteTrack(
            IMediator mediator,
            CurrentUser currentUser,
            Guid trackId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new DeleteTrackCommand(currentUser.RequiredId, trackId), cancellationToken);
            return result.ToHttpResult();
        }

        static async Task<IResult> RequestTrackUploadUrls(
            IMediator mediator,
            CurrentUser currentUser,
            RequestTrackUploadUrlsRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new RequestTrackUploadUrlsCommand(
                    currentUser.RequiredId,
                    request.PictureFileType,
                    request.PictureContentType,
                    request.AudioFileType,
                    request.AudioContentType,
                    request.ExpectedPictureSizeBytes,
                    request.ExpectedAudioSizeBytes),
                cancellationToken);

            return result.ToHttpResult();
        }

        static async Task<IResult> RequestTrackPictureUpload(
            IMediator mediator,
            CurrentUser currentUser,
            RequestTrackPictureUploadRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new RequestTrackPictureUploadCommand(
                    currentUser.RequiredId,
                    request.FileType,
                    request.ContentType,
                    request.ExpectedSizeBytes),
                cancellationToken);

            return result.ToHttpResult();
        }

        static async Task<IResult> ChangeTrack(
            IMediator mediator,
            CurrentUser currentUser,
            Guid trackId,
            ChangeTrackRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new ChangeTrackCommand(currentUser.RequiredId, trackId, request.Title, request.Tags),
                cancellationToken);

            return result.ToHttpResult(TrackResponseMapper.ToResponse);
        }

        static async Task<IResult> ChangeTrackImage(
            IMediator mediator,
            CurrentUser currentUser,
            Guid trackId,
            ChangeTrackImageRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new ChangeTrackImageCommand(currentUser.RequiredId, trackId, request.ImageIntentId),
                cancellationToken);

            return result.ToHttpResult(TrackResponseMapper.ToResponse);
        }
    }
}
