using MassTransit;
using Musify.Application.Events;
using Musify.Application.Shared;
using Musify.Infrastructure.MassTransit.Activities.Albums;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Activities.UploadIntents;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.RoutingSlip.Builders
{
    public class AlbumPictureSourceRoutingSlipBuilder
    {
        public RoutingSlipBuilder Build(CreateAlbumResourcesEvent message, Guid? correlationId)
            => BuildSlip(
                message.AlbumId,
                message.PictureIntentId,
                message.Bucket,
                message.PictureSourceKey,
                message.PictureDestinationKey,
                message.Small,
                message.Medium,
                message.Large,
                correlationId);

        public RoutingSlipBuilder Build(ChangeAlbumPictureSourceEvent message, Guid? correlationId)
            => BuildSlip(
                message.AlbumId,
                message.PictureIntentId,
                message.Bucket,
                message.PictureSourceKey,
                message.PictureDestinationKey,
                message.Small,
                message.Medium,
                message.Large,
                correlationId);

        static RoutingSlipBuilder BuildSlip(
            Guid albumId,
            Guid pictureIntentId,
            string bucket,
            string pictureSourceKey,
            string pictureDestinationKey,
            ImageSize small,
            ImageSize medium,
            ImageSize large,
            Guid? correlationId)
        {
            var routingSlipBuilder = RoutingSlipBuilderFactory.CreateProcessing(
                albumId,
                ProcessingWorkflowKind.AlbumPicture,
                correlationId);

            routingSlipBuilder.AddActivity(
                ActivityNames.CopyPictureToFinal,
                EndpointHelper.BuildExecuteActivityUri(CopyFileInBucketActivity.ExecuteEndpointName),
                new CopyFileInBucketArguments(
                    bucket,
                    pictureSourceKey,
                    bucket,
                    pictureDestinationKey));

            routingSlipBuilder.AddActivity(
                ActivityNames.ConsumeUploadIntents,
                EndpointHelper.BuildExecuteActivityUri(ConsumeUploadIntentsActivity.ExecuteEndpointName),
                new ConsumeUploadIntentsArguments([pictureIntentId]));

            routingSlipBuilder.AddActivity(
                ActivityNames.PublishAlbumPictureProcessingEvent,
                EndpointHelper.BuildExecuteActivityUri(PublishAlbumPictureProcessingEventActivity.ExecuteEndpointName),
                new PublishAlbumPictureProcessingEventArguments(
                    albumId,
                    bucket,
                    pictureDestinationKey,
                    small,
                    medium,
                    large));

            return routingSlipBuilder;
        }
    }
}
