using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Albums
{
    public union GetAlbumsByUserIdResult(PaginatedResponse<AlbumApplicationResponse>, NotFound, ValidationFailed);

    public record GetAlbumsByUserIdQuery(long UserId, int PageNumber, int PageSize)
        : IQuery<GetAlbumsByUserIdResult>;

    public class GetAlbumsByUserIdQueryHandler(IDatabase database)
        : IQueryHandler<GetAlbumsByUserIdQuery, GetAlbumsByUserIdResult>
    {
        public async ValueTask<GetAlbumsByUserIdResult> Handle(GetAlbumsByUserIdQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var userExists = await database.Users
                .AsNoTracking()
                .AnyAsync(user => user.Id == request.UserId, cancellationToken);
            if (!userExists)
                return new NotFound($"User {request.UserId} not found");

            var albumsQuery = database.Albums
                .AsNoTracking()
                .Where(album => album.OwnerUserId == request.UserId);

            var totalCount = await albumsQuery.CountAsync(cancellationToken);

            var pagedEntities = await albumsQuery
                .OrderByDescending(album => album.CreatedAt)
                .ThenBy(album => album.Id)
                .Select(album => new
                {
                    Album = album,
                    OwnerName = album.Owner.Name,
                    TrackCount = album.AlbumTracks.Count(albumTrack =>
                        albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active),
                    CoverTrackIds = album.AlbumTracks
                        .Where(albumTrack => albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active)
                        .OrderBy(albumTrack => albumTrack.TrackNumber)
                        .Take(AlbumApplicationResponse.CoverTrackCount)
                        .Select(albumTrack => albumTrack.TrackId)
                        .ToList()
                })
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var pagedAlbums = new StaticPagedList<AlbumApplicationResponse>(
                pagedEntities.Select(entry => AlbumApplicationResponse.FromEntity(
                    entry.Album,
                    entry.OwnerName,
                    entry.TrackCount,
                    entry.CoverTrackIds)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<AlbumApplicationResponse>.FromPagedList(pagedAlbums);
        }
    }
}
