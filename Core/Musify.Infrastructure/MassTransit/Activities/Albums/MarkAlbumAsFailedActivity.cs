using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.Activities.Albums
{
    /// <summary>
    /// Leaves the album without a picture when the one it was created with cannot be processed. Only the picture
    /// failed, so the album stays active. The name is kept because it is the name of the queue.
    /// </summary>
    class MarkAlbumAsFailedActivity(
        IDatabase database,
        ILogger<MarkAlbumAsFailedActivity> logger)
        : IExecuteActivity<MarkAlbumAsFailedArguments>
    {
        public const string ExecuteEndpointName = "mark-album-as-failed";

        public async Task<ExecutionResult> Execute(ExecuteContext<MarkAlbumAsFailedArguments> executeContext)
        {
            var album = await database.Albums
                .SingleOrDefaultAsync(a => a.Id == executeContext.Arguments.AlbumId, executeContext.CancellationToken);

            // All the names are equal until the picture is processed. A picture changed meanwhile is kept.
            if (album != null
                && album.Pictures != null
                && album.Pictures.SmallName == album.Pictures.OriginalName)
            {
                album.Pictures = null;
                await database.SaveChangesAsync(executeContext.CancellationToken);
                logger.LogInformation("Removed the failed picture of album {AlbumId}", executeContext.Arguments.AlbumId);
            }

            return executeContext.Completed();
        }
    }
}
