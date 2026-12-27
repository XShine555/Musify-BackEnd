using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Domain.Entities.Albums;

namespace Musify.Application.Albums.Services
{
    public static class AlbumResponseLoader
    {
        public static async Task<AlbumApplicationResponse> LoadAsync(
            IDatabase database,
            Album album,
            CancellationToken cancellationToken)
        {
            var row = await database.Albums
                .AsNoTracking()
                .Where(candidate => candidate.Id == album.Id)
                .SelectRow()
                .SingleAsync(cancellationToken);

            return row.ToResponse();
        }
    }
}
