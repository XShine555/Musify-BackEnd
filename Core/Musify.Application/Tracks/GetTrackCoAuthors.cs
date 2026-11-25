using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union GetTrackCoAuthorsResult(CoAuthorMembersApplicationResponse, NotFound, Forbidden);

    public record GetTrackCoAuthorsQuery(long UserId, Guid TrackId)
        : IQuery<GetTrackCoAuthorsResult>;

    public class GetTrackCoAuthorsQueryHandler(IDatabase database, TrackAccess trackAccess)
        : IQueryHandler<GetTrackCoAuthorsQuery, GetTrackCoAuthorsResult>
    {
        public async ValueTask<GetTrackCoAuthorsResult> Handle(
            GetTrackCoAuthorsQuery request,
            CancellationToken cancellationToken)
        {
            var track = await database.Tracks
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    item => item.Id == request.TrackId && item.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (track == null)
                return new NotFound($"Track {request.TrackId} not found");

            if (!await trackAccess.CanEditAsync(track, request.UserId, cancellationToken))
                return new Forbidden($"User {request.UserId} is not an owner or co-author of track {request.TrackId}");

            var coAuthors = await database.TrackCoAuthors
                .AsNoTracking()
                .Include(coAuthor => coAuthor.User)
                .Where(coAuthor => coAuthor.TrackId == request.TrackId)
                .OrderBy(coAuthor => coAuthor.InvitedAt)
                .ThenBy(coAuthor => coAuthor.UserId)
                .ToListAsync(cancellationToken);

            return new CoAuthorMembersApplicationResponse(
                coAuthors.Select(CoAuthorMemberApplicationResponse.FromEntity).ToList());
        }
    }
}
