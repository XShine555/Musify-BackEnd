using Mediator;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.CoAuthors;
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
                .WithSummary("Get Paginated Public PlayLists, Optionally Searching By Name.")
                .Produces<PageResponse<PlayListResponse>>()
                .ProducesValidationProblem();

            group.MapGet("/featured", GetFeaturedPlayList)
                .WithName("GetFeaturedPlayList")
                .WithSummary("Get The PlayList Featured On Home With Its Most Played Tracks.")
                .Produces<FeaturedPlayListResponse>()
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/{id}", GetPlayListById)
                .WithName("GetPlayListById")
                .WithSummary("Get A PlayList By Id.")
                .Produces<PlayListResponse>()
                .Produces(StatusCodes.Status404NotFound);

            group.MapGet("/users/{userId}", GetPlayListsByUserId)
                .WithName("GetPlayListsByUserId")
                .WithSummary("Get Paginated PlayLists For A User.")
                .Produces<PageResponse<PlayListResponse>>()
                .ProducesValidationProblem();

            group.MapGet("/{playlistId}/tracks", GetPlayListTracks)
                .WithName("GetPlayListTracks")
                .WithSummary("Get Paginated Tracks Of A PlayList.")
                .Produces<PageResponse<AddedTrackResponse>>()
                .Produces(StatusCodes.Status404NotFound)
                .ProducesValidationProblem();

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
                .Produces<PlayListResponse>(StatusCodes.Status201Created)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPut("/{playlistId}", ChangePlayList)
                .WithName("ChangePlayList")
                .WithSummary("Change A PlayList.")
                .AddEndpointFilter<ValidationFilter<ChangePlayListRequest>>()
                .RequireAuthorization()
                .Produces<PlayListResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPatch("/{playlistId}/image", ChangePlayListImage)
                .WithName("ChangePlayListImage")
                .WithSummary("Change A PlayList Image.")
                .AddEndpointFilter<ValidationFilter<ChangePlayListImageRequest>>()
                .RequireAuthorization()
                .Produces<PlayListResponse>()
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapDelete("/{playlistId}", DeletePlayList)
                .WithName("DeletePlayList")
                .WithSummary("Delete A PlayList.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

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
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapGet("/{playlistId}/co-authors", GetPlayListCoAuthors)
                .WithName("GetPlayListCoAuthors")
                .WithSummary("Get The Co-Authors And Pending Invitations Of A PlayList.")
                .RequireAuthorization()
                .Produces<CoAuthorMembersResponse>()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound);

            group.MapPost("/{playlistId}/co-authors", InvitePlayListCoAuthor)
                .WithName("InvitePlayListCoAuthor")
                .WithSummary("Invite A User To Co-Author A PlayList.")
                .AddEndpointFilter<ValidationFilter<InviteCoAuthorRequest>>()
                .RequireAuthorization()
                .Produces<CoAuthorMemberResponse>(StatusCodes.Status201Created)
                .ProducesValidationProblem()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapDelete("/{playlistId}/co-authors/{userId}", RemovePlayListCoAuthor)
                .WithName("RemovePlayListCoAuthor")
                .WithSummary("Cancel An Invitation, Remove A Co-Author Or Leave A PlayList.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status403Forbidden)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/{playlistId}/co-author-invitation/accept", AcceptPlayListCoAuthorInvitation)
                .WithName("AcceptPlayListCoAuthorInvitation")
                .WithSummary("Accept Your Invitation To Co-Author A PlayList.")
                .RequireAuthorization()
                .Produces<CoAuthorMemberResponse>()
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            group.MapPost("/{playlistId}/co-author-invitation/reject", RejectPlayListCoAuthorInvitation)
                .WithName("RejectPlayListCoAuthorInvitation")
                .WithSummary("Reject Your Invitation To Co-Author A PlayList.")
                .RequireAuthorization()
                .Produces(StatusCodes.Status204NoContent)
                .Produces(StatusCodes.Status401Unauthorized)
                .Produces(StatusCodes.Status404NotFound)
                .Produces(StatusCodes.Status409Conflict);

            return app;
        }

        static async Task<IResult> GetPlayLists(
            IMediator mediator,
            CurrentUser currentUser,
            string? name,
            CancellationToken cancellationToken,
            int pageNumber = 1,
            int pageSize = 10)
        {
            var result = await mediator.Send(new GetPlayListsQuery(name, pageNumber, pageSize, currentUser.Id), cancellationToken);
            return result switch
            {
                PaginatedResponse<PlayListApplicationResponse> value => Results.Ok(PlayListResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> GetFeaturedPlayList(
            IMediator mediator,
            CurrentUser currentUser,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(new GetFeaturedPlayListQuery(currentUser.Id), cancellationToken);
            return result switch
            {
                FeaturedPlayListApplicationResponse value => Results.Ok(PlayListResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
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
                PlayListApplicationResponse value => Results.Ok(PlayListResponseMapper.ToResponse(value)),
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
            var result = await mediator.Send(new GetPlayListsByUserIdQuery(userId, name, pageNumber, pageSize, effectiveOnlyPublic, currentUser.Id), cancellationToken);
            return result switch
            {
                PaginatedResponse<PlayListApplicationResponse> value => Results.Ok(PlayListResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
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
                PaginatedResponse<AddedTrackApplicationResponse> value => Results.Ok(TrackResponseMapper.ToResponse(value)),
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
                PlayListApplicationResponse value => Results.Created(
                    $"/playlists/{value.Id}",
                    PlayListResponseMapper.ToResponse(value)),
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
                PlayListApplicationResponse value => Results.Ok(PlayListResponseMapper.ToResponse(value)),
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
                PlayListApplicationResponse value => Results.Ok(PlayListResponseMapper.ToResponse(value)),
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

            var trackResult = await mediator.Send(new GetTrackByIdQuery(request.TrackId, currentUser.Id), cancellationToken);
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

        static async Task<IResult> GetPlayListCoAuthors(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new GetPlayListCoAuthorsQuery(currentUser.RequiredId, playlistId),
                cancellationToken);
            return result switch
            {
                CoAuthorMembersApplicationResponse value => Results.Ok(CoAuthorResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> InvitePlayListCoAuthor(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            InviteCoAuthorRequest request,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new InvitePlayListCoAuthorCommand(currentUser.RequiredId, playlistId, request.UserId),
                cancellationToken);
            return result switch
            {
                CoAuthorMemberApplicationResponse value =>
                    Results.Created($"/playlists/{playlistId}/co-authors", CoAuthorResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> RemovePlayListCoAuthor(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            long userId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new RemovePlayListCoAuthorCommand(currentUser.RequiredId, playlistId, userId),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> AcceptPlayListCoAuthorInvitation(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new AcceptPlayListCoAuthorInvitationCommand(currentUser.RequiredId, playlistId),
                cancellationToken);
            return result switch
            {
                CoAuthorMemberApplicationResponse value => Results.Ok(CoAuthorResponseMapper.ToResponse(value)),
                IAppError error => error.ToHttpResult(),
            };
        }

        static async Task<IResult> RejectPlayListCoAuthorInvitation(
            IMediator mediator,
            CurrentUser currentUser,
            Guid playlistId,
            CancellationToken cancellationToken)
        {
            var result = await mediator.Send(
                new RejectPlayListCoAuthorInvitationCommand(currentUser.RequiredId, playlistId),
                cancellationToken);
            return result switch
            {
                Success => Results.NoContent(),
                IAppError error => error.ToHttpResult(),
            };
        }
    }
}
