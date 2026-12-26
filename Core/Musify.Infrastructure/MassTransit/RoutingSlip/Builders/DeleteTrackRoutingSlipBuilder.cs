using MassTransit;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Activities.Tracks;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.RoutingSlip.Builders
{
    public class DeleteTrackRoutingSlipBuilder(
        IDatabase database,
        TrackConfiguration trackConfiguration,
        ApplicationStorageConfiguration storageConfiguration)
    {
        public async Task<RoutingSlipBuilder> BuildAsync(
            Guid trackId,
            long userId,
            Guid? correlationId,
            CancellationToken cancellationToken)
        {
            var routingSlipBuilder = RoutingSlipBuilderFactory.Create(correlationId);

            var track = await database.Tracks
                .AsNoTracking()
                .SingleOrDefaultAsync(t => t.Id == trackId, cancellationToken);

            routingSlipBuilder.AddActivity(
                ActivityNames.MarkTrackAsRemoving,
                EndpointHelper.BuildExecuteActivityUri(MarkTrackAsRemovingActivity.ExecuteEndpointName),
                new MarkTrackAsRemovingArguments(trackId));

            if (track != null)
            {
                var bucket = storageConfiguration.Bucket;

                if (!string.IsNullOrEmpty(track.Pictures.OriginalName))
                {
                    var originalPictureKeys = await OriginalFileKeys.FindAsync(
                        database,
                        track.Pictures.OriginalKey,
                        track.Pictures.OriginalName,
                        userId,
                        trackConfiguration.Routes.BuildOriginalPicturePath,
                        cancellationToken);
                    foreach (var originalPictureKey in originalPictureKeys)
                    {
                        routingSlipBuilder.AddActivity(
                            ActivityNames.RemoveTrackOriginalPicture,
                            EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                            new RemoveFileFromBucketArguments(bucket, originalPictureKey));
                    }
                }

                if (track.Pictures.IsProcessed)
                {
                    routingSlipBuilder.AddActivity(
                        ActivityNames.RemoveTrackSmallPicture,
                        EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                        new RemoveFileFromBucketArguments(
                            bucket,
                            trackConfiguration.Routes.BuildSmallPicturePath(track.Pictures.SmallName)));

                    routingSlipBuilder.AddActivity(
                        ActivityNames.RemoveTrackMediumPicture,
                        EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                        new RemoveFileFromBucketArguments(
                            bucket,
                            trackConfiguration.Routes.BuildMediumPicturePath(track.Pictures.MediumName)));

                    routingSlipBuilder.AddActivity(
                        ActivityNames.RemoveTrackLargePicture,
                        EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                        new RemoveFileFromBucketArguments(
                            bucket,
                            trackConfiguration.Routes.BuildLargePicturePath(track.Pictures.LargeName)));
                }

                if (!string.IsNullOrEmpty(track.Audio.OriginalName))
                {
                    var originalAudioKeys = await OriginalFileKeys.FindAsync(
                        database,
                        track.Audio.OriginalKey,
                        track.Audio.OriginalName,
                        userId,
                        trackConfiguration.Routes.BuildOriginalAudioPath,
                        cancellationToken);
                    foreach (var originalAudioKey in originalAudioKeys)
                    {
                        routingSlipBuilder.AddActivity(
                            ActivityNames.RemoveTrackOriginalAudio,
                            EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                            new RemoveFileFromBucketArguments(bucket, originalAudioKey));
                    }
                }

                if (track.Audio.IsProcessed)
                {
                    routingSlipBuilder.AddActivity(
                        ActivityNames.RemoveTrackProcessedAudio,
                        EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                        new RemoveFileFromBucketArguments(
                            bucket,
                            trackConfiguration.Routes.BuildProcessedAudioPath(track.Audio.FolderName),
                            IsFolder: true));
                }
            }

            routingSlipBuilder.AddActivity(
                ActivityNames.DeleteTrackFromDb,
                EndpointHelper.BuildExecuteActivityUri(DeleteTrackFromDbActivity.ExecuteEndpointName),
                new DeleteTrackFromDbArguments(trackId));

            return routingSlipBuilder;
        }
    }
}
