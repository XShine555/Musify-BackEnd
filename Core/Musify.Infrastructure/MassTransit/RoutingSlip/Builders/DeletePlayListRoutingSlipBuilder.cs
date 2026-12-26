using MassTransit;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Activities.PlayLists;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.RoutingSlip.Builders
{
    public class DeletePlayListRoutingSlipBuilder(
        IDatabase database,
        PlayListConfiguration playListConfiguration,
        ApplicationStorageConfiguration storageConfiguration)
    {
        public async Task<RoutingSlipBuilder> BuildAsync(
            Guid playListId,
            long userId,
            Guid? correlationId,
            CancellationToken cancellationToken)
        {
            var routingSlipBuilder = RoutingSlipBuilderFactory.Create(correlationId);

            var playList = await database.PlayLists
                .AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == playListId, cancellationToken);

            routingSlipBuilder.AddActivity(
                ActivityNames.MarkPlayListAsRemoving,
                EndpointHelper.BuildExecuteActivityUri(MarkPlayListAsRemovingActivity.ExecuteEndpointName),
                new MarkPlayListAsRemovingArguments(playListId));

            if (playList != null && playList.Pictures != null)
            {
                var bucket = storageConfiguration.Bucket;
                var routes = playListConfiguration.Routes;

                if (!string.IsNullOrEmpty(playList.Pictures.OriginalName))
                {
                    var originalKeys = await OriginalFileKeys.FindAsync(
                        database,
                        playList.Pictures.OriginalKey,
                        playList.Pictures.OriginalName,
                        userId,
                        routes.BuildOriginalPicturePath,
                        cancellationToken);
                    foreach (var originalKey in originalKeys)
                    {
                        routingSlipBuilder.AddActivity(
                            ActivityNames.RemovePlayListOriginalPicture,
                            EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                            new RemoveFileFromBucketArguments(bucket, originalKey));
                    }
                }

                if (!string.IsNullOrEmpty(playList.Pictures.SmallName))
                {
                    routingSlipBuilder.AddActivity(
                        ActivityNames.RemovePlayListSmallPicture,
                        EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                        new RemoveFileFromBucketArguments(
                            bucket,
                            routes.BuildSmallPicturePath(playList.Pictures.SmallName)));
                }

                if (!string.IsNullOrEmpty(playList.Pictures.MediumName))
                {
                    routingSlipBuilder.AddActivity(
                        ActivityNames.RemovePlayListMediumPicture,
                        EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                        new RemoveFileFromBucketArguments(
                            bucket,
                            routes.BuildMediumPicturePath(playList.Pictures.MediumName)));
                }

                if (!string.IsNullOrEmpty(playList.Pictures.LargeName))
                {
                    routingSlipBuilder.AddActivity(
                        ActivityNames.RemovePlayListLargePicture,
                        EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                        new RemoveFileFromBucketArguments(
                            bucket,
                            routes.BuildLargePicturePath(playList.Pictures.LargeName)));
                }
            }

            routingSlipBuilder.AddActivity(
                ActivityNames.DeletePlayListFromDb,
                EndpointHelper.BuildExecuteActivityUri(DeletePlayListFromDbActivity.ExecuteEndpointName),
                new DeletePlayListFromDbArguments(playListId));

            return routingSlipBuilder;
        }
    }
}
