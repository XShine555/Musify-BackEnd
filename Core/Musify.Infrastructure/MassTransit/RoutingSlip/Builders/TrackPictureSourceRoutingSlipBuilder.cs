using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Activities.Tracks;
using Musify.Infrastructure.MassTransit.Activities.UploadIntents;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.RoutingSlip.Builders
{
    public class TrackPictureSourceRoutingSlipBuilder
    {
        public RoutingSlipBuilder Build(ChangeTrackPictureSourceEvent message, Guid? correlationId)
        {
            var builder = RoutingSlipBuilderFactory.CreateProcessing(
                message.TrackId,
                ProcessingWorkflowKind.TrackPicture,
                correlationId);

            builder.AddActivity(
                ActivityNames.CopyPictureToFinal,
                EndpointHelper.BuildExecuteActivityUri(CopyFileInBucketActivity.ExecuteEndpointName),
                new CopyFileInBucketArguments(
                    message.Bucket,
                    message.PictureSourceKey,
                    message.Bucket,
                    message.PictureDestinationKey));

            builder.AddActivity(
                ActivityNames.ConsumeUploadIntents,
                EndpointHelper.BuildExecuteActivityUri(ConsumeUploadIntentsActivity.ExecuteEndpointName),
                new ConsumeUploadIntentsArguments([message.PictureIntentId]));

            builder.AddActivity(
                ActivityNames.PublishTrackPictureProcessingEvent,
                EndpointHelper.BuildExecuteActivityUri(PublishTrackPictureProcessingEventActivity.ExecuteEndpointName),
                new PublishTrackPictureProcessingEventArguments(
                    message.TrackId,
                    message.Bucket,
                    message.PictureDestinationKey,
                    message.Small,
                    message.Medium,
                    message.Large));

            return builder;
        }
    }
}
