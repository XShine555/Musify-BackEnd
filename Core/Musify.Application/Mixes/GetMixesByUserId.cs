using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Mixes.Responses;
using Musify.Application.Shared.Results;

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
                .OrderBy(mix => mix.Position)
                .Select(MixProjection.ToResponse)
                .ToListAsync(cancellationToken);

            return mixes
                .Select(mix => mix with { Items = mix.Items.Take(MixApplicationResponse.CoverItemCount).ToList() })
                .ToList();
        }
    }
}
