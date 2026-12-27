using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.Activities.Tracks;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.RoutingSlip.Builders
{
    public class CreateTrackRoutingSlipBuilder
    {
        public RoutingSlipBuilder Build(CreateTrackResourcesEvent message, Guid? correlationId)
        {
            var routingSlipBuilder = RoutingSlipBuilderFactory.CreateProcessing(
                message.TrackId,
                ProcessingWorkflowKind.TrackSource,
                correlationId);

            routingSlipBuilder.AddCopyUpload(
                ActivityNames.CopyPictureToFinal,
                message.Bucket,
                message.PictureSourceKey,
                message.PictureDestinationKey);

            routingSlipBuilder.AddCopyUpload(
                ActivityNames.CopyAudioToFinal,
                message.Bucket,
                message.AudioSourceKey,
                message.AudioDestinationKey);

            routingSlipBuilder.AddConsumeUploadIntents(message.PictureIntentId, message.AudioIntentId);

            routingSlipBuilder.AddActivity(
                ActivityNames.PublishTrackProcessingEvents,
                EndpointHelper.BuildExecuteActivityUri(PublishTrackProcessingEventsActivity.ExecuteEndpointName),
                new PublishTrackProcessingEventsArguments(
                    message.TrackId,
                    message.Bucket,
                    message.PictureDestinationKey,
                    message.AudioDestinationKey,
                    message.AudioProcessedFolderKey,
                    message.Small,
                    message.Medium,
                    message.Large));

            return routingSlipBuilder;
        }
    }
}
