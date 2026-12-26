using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.Activities.PlayLists
{
    /// <summary>
    /// Leaves the playlist without a picture when the one it was created with cannot be processed. Only the picture
    /// failed, so the playlist stays active. The name is kept because it is the name of the queue.
    /// </summary>
    class MarkPlayListAsFailedActivity(
        IDatabase database,
        ILogger<MarkPlayListAsFailedActivity> logger)
        : IExecuteActivity<MarkPlayListAsFailedArguments>
    {
        public const string ExecuteEndpointName = "mark-play-list-as-failed";

        public async Task<ExecutionResult> Execute(ExecuteContext<MarkPlayListAsFailedArguments> executeContext)
        {
            var playList = await database.PlayLists
                .SingleOrDefaultAsync(p => p.Id == executeContext.Arguments.PlayListId, executeContext.CancellationToken);

            // All the names are equal until the picture is processed. A picture changed meanwhile is kept.
            if (playList != null
                && playList.Pictures != null
                && playList.Pictures.SmallName == playList.Pictures.OriginalName)
            {
                playList.Pictures = null;
                await database.SaveChangesAsync(executeContext.CancellationToken);
                logger.LogInformation("Removed the failed picture of playlist {PlayListId}", executeContext.Arguments.PlayListId);
            }

            return executeContext.Completed();
        }
    }
}
