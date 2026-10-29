using MassTransit;
using MassTransit.Courier.Contracts;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Activities.Tracks;
using Musify.Infrastructure.MassTransit.Activities.UploadIntents;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Consumers;

namespace Musify.Infrastructure.MassTransit.RoutingSlip.Builders
{
    public class TrackPictureSourceRoutingSlipBuilder
    {
        public RoutingSlipBuilder Build(UpdateTrackPictureSourceEvent message, Guid? correlationId)
        {
            var builder = new RoutingSlipBuilder(NewId.NextGuid());
            builder.AddVariable(RoutingSlipVariableNames.Workflow.CorrelationId, correlationId ?? Guid.Empty);
            builder.AddSubscription(
                EndpointHelper.BuildConsumerUri(RoutingSlipCleanUpConsumer.QueueName),
                RoutingSlipEvents.Completed | RoutingSlipEvents.Faulted);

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
