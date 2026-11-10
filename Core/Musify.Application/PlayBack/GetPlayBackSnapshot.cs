using Mediator;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;

namespace Musify.Application.PlayBack
{
    public record GetPlayBackSnapshotQuery(long UserId) : IQuery<PlayBackSnapShot>;

    public class GetPlayBackSnapshotQueryHandler(PlayBackSnapshotReader snapshotReader)
        : IQueryHandler<GetPlayBackSnapshotQuery, PlayBackSnapShot>
    {
        public ValueTask<PlayBackSnapShot> Handle(
            GetPlayBackSnapshotQuery query,
            CancellationToken cancellationToken)
        {
            return new ValueTask<PlayBackSnapShot>(snapshotReader.GetAsync(query.UserId, cancellationToken));
        }
    }
}
