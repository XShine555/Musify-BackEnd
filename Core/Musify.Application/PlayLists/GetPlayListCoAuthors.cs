using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union GetPlayListCoAuthorsResult(CoAuthorMembersApplicationResponse, NotFound, Forbidden);

    public record GetPlayListCoAuthorsQuery(long UserId, Guid PlayListId)
        : IQuery<GetPlayListCoAuthorsResult>;

    public class GetPlayListCoAuthorsQueryHandler(IDatabase database, PlayListAccess playListAccess)
        : IQueryHandler<GetPlayListCoAuthorsQuery, GetPlayListCoAuthorsResult>
    {
        public async ValueTask<GetPlayListCoAuthorsResult> Handle(
            GetPlayListCoAuthorsQuery request,
            CancellationToken cancellationToken)
        {
            var playList = await database.PlayLists
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    item => item.Id == request.PlayListId && item.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (playList == null)
                return new NotFound($"Playlist {request.PlayListId} not found");

            if (!await playListAccess.CanEditAsync(playList, request.UserId, cancellationToken))
            {
                return new Forbidden(
                    $"User {request.UserId} is not an owner or co-author of playlist {request.PlayListId}");
            }

            var coAuthors = await database.PlayListCoAuthors
                .AsNoTracking()
                .Include(coAuthor => coAuthor.User)
                .Where(coAuthor => coAuthor.PlayListId == request.PlayListId)
                .OrderBy(coAuthor => coAuthor.InvitedAt)
                .ThenBy(coAuthor => coAuthor.UserId)
                .ToListAsync(cancellationToken);

            return new CoAuthorMembersApplicationResponse(
                coAuthors.Select(CoAuthorMemberApplicationResponse.FromEntity).ToList());
        }
    }
}
