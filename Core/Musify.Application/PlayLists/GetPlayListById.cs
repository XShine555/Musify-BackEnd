using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union GetPlayListByIdResult(PlayListApplicationResponse, NotFound);

    public record GetPlayListByIdQuery(Guid Id, long? RequestingUserId)
        : IQuery<GetPlayListByIdResult>;

    public class GetPlayListByIdQueryHandler(IDatabase database, PlayListAccess playListAccess)
        : IQueryHandler<GetPlayListByIdQuery, GetPlayListByIdResult>
    {
        public async ValueTask<GetPlayListByIdResult> Handle(GetPlayListByIdQuery request, CancellationToken cancellationToken)
        {
            var row = await database.PlayLists
                .AsNoTracking()
                .IncludeAcceptedCoAuthors()
                .Where(p => p.Id == request.Id)
                .SelectRow()
                .SingleOrDefaultAsync(cancellationToken);

            if (row == null)
                return new NotFound($"Playlist {request.Id} not found");

            if (row.PlayList.LifeCycleStatus != LifeCycleStatus.Active)
                return new NotFound($"Playlist {request.Id} not found");

            if (!await playListAccess.CanViewAsync(row.PlayList, request.RequestingUserId, cancellationToken))
                return new NotFound($"Playlist {request.Id} is private and not accessible to user {request.RequestingUserId}");

            return row.ToResponse(request.RequestingUserId);
        }
    }
}
