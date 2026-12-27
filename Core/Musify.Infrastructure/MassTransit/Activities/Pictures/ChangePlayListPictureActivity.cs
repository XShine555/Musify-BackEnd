using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Logs;

namespace Musify.Infrastructure.MassTransit.Activities.Pictures
{
    class ChangePlayListPictureActivity(
        IDatabase database,
        IServiceScopeFactory scopeFactory,
        ILogger<ChangePlayListPictureActivity> logger)
        : IActivity<ChangePlayListPictureArguments, ChangePlayListPictureLog>
    {
        public const string ExecuteEndpointName = "change-play-list-picture";

        public async Task<ExecutionResult> Execute(ExecuteContext<ChangePlayListPictureArguments> executeContext)
        {
            var resized = ResizedPictures.Read(
                executeContext,
                executeContext.Arguments.SmallPictureVariable,
                executeContext.Arguments.MediumPictureVariable,
                executeContext.Arguments.LargePictureVariable);

            await using var outbox = new OutboxScope(scopeFactory);
            await using var transaction = await PictureChangeLock.AcquireAsync(
                outbox.Database,
                outbox.Database.PlayLists.Where(playList => playList.Id == executeContext.Arguments.PlayListId),
                executeContext.CancellationToken);

            var playList = await outbox.Database.PlayLists.FindAsync(
                [executeContext.Arguments.PlayListId],
                cancellationToken: executeContext.CancellationToken);

            if (playList == null || playList.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogWarning("Playlist {PlayListId} not found",
                    executeContext.Arguments.PlayListId);
                throw new InvalidOperationException($"PlayList with id {executeContext.Arguments.PlayListId} not found");
            }

            var log = new ChangePlayListPictureLog(
                playList.Id,
                playList.Pictures?.OriginalName,
                playList.Pictures?.SmallName,
                playList.Pictures?.MediumName,
                playList.Pictures?.LargeName);

            var previousPictures = playList.Pictures;
            var pictures = CoverChange.CreatePictures(executeContext.Arguments.OriginalPictureKey, resized);
            playList.Pictures = pictures;

            await outbox.PublishEndpoint.Publish(
                new PlayListPictureProcessed(executeContext.Arguments.PlayListId),
                executeContext.CancellationToken);

            await CoverChange.PublishDeletionOfReplacedAsync(
                outbox.PublishEndpoint,
                UploadIntentPurpose.PlayListPicture,
                playList.UserId,
                previousPictures,
                pictures,
                executeContext.CancellationToken);

            await outbox.Database.SaveChangesAsync(executeContext.CancellationToken);
            await transaction.CommitAsync(executeContext.CancellationToken);

            logger.LogInformation("Changed playlist {PlayListId} pictures",
                executeContext.Arguments.PlayListId);

            return executeContext.Completed(log);
        }

        public async Task<CompensationResult> Compensate(CompensateContext<ChangePlayListPictureLog> compensateContext)
        {
            try
            {
                var playList = await database.PlayLists.FindAsync(
                    [compensateContext.Log.PlayListId],
                    cancellationToken: compensateContext.CancellationToken);

                if (playList == null)
                    return compensateContext.Compensated();

                playList.Pictures = CoverChange.RestorePictures(
                    compensateContext.Log.PreviousOriginalPictureKey,
                    compensateContext.Log.PreviousSmallPictureKey,
                    compensateContext.Log.PreviousMediumPictureKey,
                    compensateContext.Log.PreviousLargePictureKey);

                await database.SaveChangesAsync(compensateContext.CancellationToken);

                return compensateContext.Compensated();
            }
            catch (Exception exception) when (!compensateContext.CancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to compensate playlist {PlayListId} pictures", compensateContext.Log.PlayListId);
                return compensateContext.Failed(exception);
            }
        }
    }
}
