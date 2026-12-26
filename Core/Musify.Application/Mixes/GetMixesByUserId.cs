using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Mixes.Responses;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Mixes
{
    public union GetMixesByUserIdResult(IReadOnlyList<MixApplicationResponse>);

    public record GetMixesByUserIdQuery(long UserId)
        : IQuery<GetMixesByUserIdResult>;

    public class GetMixesByUserIdQueryHandler(IDatabase database)
        : IQueryHandler<GetMixesByUserIdQuery, GetMixesByUserIdResult>
    {
        public async ValueTask<GetMixesByUserIdResult> Handle(GetMixesByUserIdQuery request, CancellationToken cancellationToken)
        {
            var mixes = await database.Mixes
                .AsNoTracking()
                .Where(mix => mix.UserId == request.UserId)
                .Include(mix => mix.Items.Where(item => item.Track.LifeCycleStatus == LifeCycleStatus.Active))
                .OrderBy(mix => mix.Position)
                .ToListAsync(cancellationToken);

            var responses = new List<MixApplicationResponse>(mixes.Count);
            foreach (var mix in mixes)
            {
                var orderedItems = mix.Items.OrderBy(item => item.Position).ToList();
                var coverItems = await MixItemMapper.ToResponsesAsync(
                    database, orderedItems.Take(MixApplicationResponse.CoverItemCount).ToList(), cancellationToken);

                responses.Add(new MixApplicationResponse(mix.Id, mix.Title, mix.Subtitle, orderedItems.Count, coverItems));
            }

            return responses;
        }
    }
}
