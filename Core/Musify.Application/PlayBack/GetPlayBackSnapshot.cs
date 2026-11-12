using Mediator;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;

namespace Musify.Application.PlayBack
{
    public record GetPlayBackSnapShotQuery(long UserId) : IQuery<PlayBackSnapShot>;

    public class GetPlayBackSnapShotQueryHandler(PlayBackSnapShotReader snapShotReader)
        : IQueryHandler<GetPlayBackSnapShotQuery, PlayBackSnapShot>
    {
        public ValueTask<PlayBackSnapShot> Handle(
            GetPlayBackSnapShotQuery query,
            CancellationToken cancellationToken)
        {
            return new ValueTask<PlayBackSnapShot>(snapShotReader.GetAsync(query.UserId, cancellationToken));
        }
    }
}
