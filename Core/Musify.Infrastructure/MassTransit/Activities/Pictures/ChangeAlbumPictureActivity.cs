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
    class ChangeAlbumPictureActivity(
        IDatabase database,
        IServiceScopeFactory scopeFactory,
        ILogger<ChangeAlbumPictureActivity> logger)
        : IActivity<ChangeAlbumPictureArguments, ChangeAlbumPictureLog>
    {
        public const string ExecuteEndpointName = "change-album-picture";

        public async Task<ExecutionResult> Execute(ExecuteContext<ChangeAlbumPictureArguments> executeContext)
        {
            var resized = ResizedPictures.Read(
                executeContext,
                executeContext.Arguments.SmallPictureVariable,
                executeContext.Arguments.MediumPictureVariable,
                executeContext.Arguments.LargePictureVariable);

            await using var outbox = new OutboxScope(scopeFactory);
            await using var transaction = await PictureChangeLock.AcquireAsync(
                outbox.Database,
                outbox.Database.Albums.Where(album => album.Id == executeContext.Arguments.AlbumId),
                executeContext.CancellationToken);

            var album = await outbox.Database.Albums.FindAsync(
                [executeContext.Arguments.AlbumId],
                cancellationToken: executeContext.CancellationToken);

            if (album == null)
            {
                logger.LogWarning("Album {AlbumId} not found",
                    executeContext.Arguments.AlbumId);
                throw new InvalidOperationException($"Album with id {executeContext.Arguments.AlbumId} not found");
            }

            var log = new ChangeAlbumPictureLog(
                album.Id,
                album.Pictures?.OriginalName,
                album.Pictures?.SmallName,
                album.Pictures?.MediumName,
                album.Pictures?.LargeName);

            var previousPictures = album.Pictures;
            var pictures = CoverChange.CreatePictures(executeContext.Arguments.OriginalPictureKey, resized);
            album.Pictures = pictures;

            await outbox.PublishEndpoint.Publish(
                new AlbumPictureProcessed(executeContext.Arguments.AlbumId),
                executeContext.CancellationToken);

            await CoverChange.PublishDeletionOfReplacedAsync(
                outbox.PublishEndpoint,
                UploadIntentPurpose.AlbumPicture,
                album.OwnerUserId,
                previousPictures,
                pictures,
                executeContext.CancellationToken);

            await outbox.Database.SaveChangesAsync(executeContext.CancellationToken);
            await transaction.CommitAsync(executeContext.CancellationToken);

            logger.LogInformation("Changed album {AlbumId} pictures",
                executeContext.Arguments.AlbumId);

            return executeContext.Completed(log);
        }

        public async Task<CompensationResult> Compensate(CompensateContext<ChangeAlbumPictureLog> compensateContext)
        {
            try
            {
                var album = await database.Albums.FindAsync(
                    [compensateContext.Log.AlbumId],
                    cancellationToken: compensateContext.CancellationToken);

                if (album == null)
                    return compensateContext.Compensated();

                album.Pictures = CoverChange.RestorePictures(
                    compensateContext.Log.PreviousOriginalPictureKey,
                    compensateContext.Log.PreviousSmallPictureKey,
                    compensateContext.Log.PreviousMediumPictureKey,
                    compensateContext.Log.PreviousLargePictureKey);

                await database.SaveChangesAsync(compensateContext.CancellationToken);

                return compensateContext.Compensated();
            }
            catch (Exception exception) when (!compensateContext.CancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to compensate album {AlbumId} pictures", compensateContext.Log.AlbumId);
                return compensateContext.Failed(exception);
            }
        }
    }
}
