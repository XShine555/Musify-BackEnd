using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Mixes.Responses;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Mixes
{
    public union GetMixByIdResult(MixApplicationResponse, NotFound);

    public record GetMixByIdQuery(long UserId, Guid MixId)
        : IQuery<GetMixByIdResult>;

    public class GetMixByIdQueryHandler(IDatabase database)
        : IQueryHandler<GetMixByIdQuery, GetMixByIdResult>
    {
        public async ValueTask<GetMixByIdResult> Handle(GetMixByIdQuery request, CancellationToken cancellationToken)
        {
            var mix = await database.Mixes
                .AsNoTracking()
                .Include(mix => mix.Items.Where(item => item.Track.LifeCycleStatus == LifeCycleStatus.Active))
                .SingleOrDefaultAsync(mix => mix.Id == request.MixId && mix.UserId == request.UserId, cancellationToken);

            if (mix == null)
                return new NotFound($"Mix {request.MixId} was not found");

            var orderedItems = mix.Items.OrderBy(item => item.Position).ToList();
            var items = await MixItemMapper.ToResponsesAsync(database, orderedItems, cancellationToken);

            return new MixApplicationResponse(mix.Id, mix.Title, mix.Subtitle, items.Count, items);
        }
    }
}
