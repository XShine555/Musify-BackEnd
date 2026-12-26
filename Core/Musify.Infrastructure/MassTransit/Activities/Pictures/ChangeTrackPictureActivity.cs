using MassTransit;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Logs;

namespace Musify.Infrastructure.MassTransit.Activities.Pictures
{
    class ChangeTrackPictureActivity(
        IDatabase database,
        IPublishEndpoint publishEndpoint,
        ILogger<ChangeTrackPictureActivity> logger)
        : IActivity<ChangeTrackPictureArguments, ChangeTrackPictureLog>
    {
        public const string ExecuteEndpointName = "change-track-picture";

        public async Task<ExecutionResult> Execute(ExecuteContext<ChangeTrackPictureArguments> executeContext)
        {
            var smallResizedVariable = executeContext.GetVariable<string>(executeContext.Arguments.SmallPictureVariable);
            ArgumentNullException.ThrowIfNull(smallResizedVariable, nameof(smallResizedVariable));
            var mediumResizedVariable = executeContext.GetVariable<string>(executeContext.Arguments.MediumPictureVariable);
            ArgumentNullException.ThrowIfNull(mediumResizedVariable, nameof(mediumResizedVariable));
            var largeResizedVariable = executeContext.GetVariable<string>(executeContext.Arguments.LargePictureVariable);
            ArgumentNullException.ThrowIfNull(largeResizedVariable, nameof(largeResizedVariable));

            await using var transaction = await PictureChangeLock.AcquireAsync(
                database,
                database.Tracks.Where(track => track.Id == executeContext.Arguments.TrackId),
                executeContext.CancellationToken);

            var track = await database.Tracks.FindAsync(
                [executeContext.Arguments.TrackId],
                cancellationToken: executeContext.CancellationToken);

            if (track == null || track.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogWarning("Track {TrackId} not found",
                    executeContext.Arguments.TrackId);
                throw new InvalidOperationException($"Track with id {executeContext.Arguments.TrackId} not found");
            }

            var log = new ChangeTrackPictureLog(
                track.Id,
                track.Pictures.OriginalName,
                track.Pictures.SmallName,
                track.Pictures.MediumName,
                track.Pictures.LargeName,
                track.Pictures.ProcessingStatus);

            var deletePrevious = new DeletePicturesEvent(
                UploadIntentPurpose.TrackPicture,
                track.OwnerUserId,
                track.Pictures.OriginalKey,
                track.Pictures.OriginalName,
                track.Pictures.SmallName,
                track.Pictures.MediumName,
                track.Pictures.LargeName);

            track.Pictures.OriginalName = Path.GetFileName(executeContext.Arguments.OriginalPictureKey);
            track.Pictures.OriginalKey = executeContext.Arguments.OriginalPictureKey;
            track.Pictures.SmallName = Path.GetFileName(smallResizedVariable);
            track.Pictures.MediumName = Path.GetFileName(mediumResizedVariable);
            track.Pictures.LargeName = Path.GetFileName(largeResizedVariable);
            track.Pictures.ProcessingStatus = ProcessingStatus.Completed;

            await database.SaveChangesAsync(executeContext.CancellationToken);
            await transaction.CommitAsync(executeContext.CancellationToken);

            logger.LogInformation("Changed track {TrackId} pictures",
                executeContext.Arguments.TrackId);

            await publishEndpoint.Publish(
                new TrackPictureProcessed(executeContext.Arguments.TrackId),
                executeContext.CancellationToken);

            // A creation stores the name of its picture before it is processed: nothing was replaced then.
            if (deletePrevious.OriginalName != track.Pictures.OriginalName)
                await publishEndpoint.Publish(deletePrevious, executeContext.CancellationToken);

            return executeContext.Completed(log);
        }

        public async Task<CompensationResult> Compensate(CompensateContext<ChangeTrackPictureLog> compensateContext)
        {
            try
            {
                var track = await database.Tracks.FindAsync(
                    [compensateContext.Log.TrackId],
                    cancellationToken: compensateContext.CancellationToken);

                if (track == null)
                    return compensateContext.Compensated();

                track.Pictures.OriginalName = compensateContext.Log.PreviousOriginalPictureKey;
                track.Pictures.OriginalKey = null;
                track.Pictures.SmallName = compensateContext.Log.PreviousSmallPictureKey;
                track.Pictures.MediumName = compensateContext.Log.PreviousMediumPictureKey;
                track.Pictures.LargeName = compensateContext.Log.PreviousLargePictureKey;
                track.Pictures.ProcessingStatus = compensateContext.Log.PreviousProcessingStatus;

                await database.SaveChangesAsync(compensateContext.CancellationToken);

                return compensateContext.Compensated();
            }
            catch (Exception exception) when (!compensateContext.CancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to compensate track {TrackId} pictures", compensateContext.Log.TrackId);
                return compensateContext.Failed(exception);
            }
        }
    }
}
