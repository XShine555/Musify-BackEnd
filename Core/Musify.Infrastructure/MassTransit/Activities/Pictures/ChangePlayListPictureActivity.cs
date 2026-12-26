using MassTransit;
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
        IPublishEndpoint publishEndpoint,
        ILogger<ChangePlayListPictureActivity> logger)
        : IActivity<ChangePlayListPictureArguments, ChangePlayListPictureLog>
    {
        public const string ExecuteEndpointName = "change-play-list-picture";

        public async Task<ExecutionResult> Execute(ExecuteContext<ChangePlayListPictureArguments> executeContext)
        {
            var smallResizedVariable = executeContext.GetVariable<string>(executeContext.Arguments.SmallPictureVariable);
            ArgumentNullException.ThrowIfNull(smallResizedVariable, nameof(smallResizedVariable));
            var mediumResizedVariable = executeContext.GetVariable<string>(executeContext.Arguments.MediumPictureVariable);
            ArgumentNullException.ThrowIfNull(mediumResizedVariable, nameof(mediumResizedVariable));
            var largeResizedVariable = executeContext.GetVariable<string>(executeContext.Arguments.LargePictureVariable);
            ArgumentNullException.ThrowIfNull(largeResizedVariable, nameof(largeResizedVariable));

            await using var transaction = await PictureChangeLock.AcquireAsync(
                database,
                database.PlayLists.Where(playList => playList.Id == executeContext.Arguments.PlayListId),
                executeContext.CancellationToken);

            var playList = await database.PlayLists.FindAsync(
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
            var pictures = new PlayListPictures
            {
                OriginalName = Path.GetFileName(executeContext.Arguments.OriginalPictureKey),
                OriginalKey = executeContext.Arguments.OriginalPictureKey,
                SmallName = Path.GetFileName(smallResizedVariable),
                MediumName = Path.GetFileName(mediumResizedVariable),
                LargeName = Path.GetFileName(largeResizedVariable)
            };
            playList.Pictures = pictures;

            await database.SaveChangesAsync(executeContext.CancellationToken);
            await transaction.CommitAsync(executeContext.CancellationToken);

            logger.LogInformation("Changed playlist {PlayListId} pictures",
                executeContext.Arguments.PlayListId);

            await publishEndpoint.Publish(
                new PlayListPictureProcessed(executeContext.Arguments.PlayListId),
                executeContext.CancellationToken);

            // A creation stores the names of its picture before it is processed: nothing was replaced then.
            if (previousPictures != null && previousPictures.OriginalName != pictures.OriginalName)
            {
                await publishEndpoint.Publish(
                    new DeletePicturesEvent(
                        UploadIntentPurpose.PlayListPicture,
                        playList.UserId,
                        previousPictures.OriginalKey,
                        previousPictures.OriginalName,
                        previousPictures.SmallName,
                        previousPictures.MediumName,
                        previousPictures.LargeName),
                    executeContext.CancellationToken);
            }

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

                playList.Pictures = RestorePictures(compensateContext.Log);

                await database.SaveChangesAsync(compensateContext.CancellationToken);

                return compensateContext.Compensated();
            }
            catch (Exception exception) when (!compensateContext.CancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to compensate playlist {PlayListId} pictures", compensateContext.Log.PlayListId);
                return compensateContext.Failed(exception);
            }
        }

        static PlayListPictures? RestorePictures(ChangePlayListPictureLog log)
        {
            if (log.PreviousOriginalPictureKey == null
                || log.PreviousSmallPictureKey == null
                || log.PreviousMediumPictureKey == null
                || log.PreviousLargePictureKey == null)
            {
                return null;
            }

            return new PlayListPictures
            {
                OriginalName = log.PreviousOriginalPictureKey,
                SmallName = log.PreviousSmallPictureKey,
                MediumName = log.PreviousMediumPictureKey,
                LargeName = log.PreviousLargePictureKey
            };
        }
    }
}
