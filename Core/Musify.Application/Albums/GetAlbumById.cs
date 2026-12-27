using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums.Responses;
using Musify.Application.Albums.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Albums
{
    public union GetAlbumByIdResult(AlbumApplicationResponse, NotFound);

    public record GetAlbumByIdQuery(Guid Id)
        : IQuery<GetAlbumByIdResult>;

    public class GetAlbumByIdQueryHandler(IDatabase database)
        : IQueryHandler<GetAlbumByIdQuery, GetAlbumByIdResult>
    {
        public async ValueTask<GetAlbumByIdResult> Handle(GetAlbumByIdQuery request, CancellationToken cancellationToken)
        {
            var album = await database.Albums
                .AsNoTracking()
                .Where(a => a.Id == request.Id)
                .SelectRow()
                .SingleOrDefaultAsync(cancellationToken);

            if (album == null)
                return new NotFound($"Album {request.Id} not found");

            return album.ToResponse();
        }
    }
}
