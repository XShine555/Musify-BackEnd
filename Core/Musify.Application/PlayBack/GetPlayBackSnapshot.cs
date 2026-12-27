using Mediator;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;

namespace Musify.Application.PlayBack
{
    public record GetPlayBackSnapshotQuery(long UserId) : IQuery<PlayBackSnapshot>;

    public class GetPlayBackSnapshotQueryHandler(PlayBackSnapshotReader snapshotReader)
        : IQueryHandler<GetPlayBackSnapshotQuery, PlayBackSnapshot>
    {
        public ValueTask<PlayBackSnapshot> Handle(
            GetPlayBackSnapshotQuery query,
            CancellationToken cancellationToken)
        {
            return new ValueTask<PlayBackSnapshot>(snapshotReader.GetAsync(query.UserId, cancellationToken));
        }
    }
}
