using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Mixes.Responses;
using Musify.Application.Shared.Results;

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
                .Where(mix => mix.Id == request.MixId && mix.UserId == request.UserId)
                .Select(MixProjection.ToResponse)
                .SingleOrDefaultAsync(cancellationToken);

            if (mix == null)
                return new NotFound($"Mix {request.MixId} was not found");

            return mix;
        }
    }
}
