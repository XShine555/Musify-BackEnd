using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Activities.Tracks;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.RoutingSlip;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class TrackProcessingFailedConsumer : IConsumer<TrackProcessingFailed>
    {
        public async Task Consume(ConsumeContext<TrackProcessingFailed> context)
        {
            var message = context.Message;

            var builder = RoutingSlipBuilderFactory.Create(context.CorrelationId);

            builder.AddActivity(
                ActivityNames.MarkTrackAsFailed,
                EndpointHelper.BuildExecuteActivityUri(MarkTrackAsFailedActivity.ExecuteEndpointName),
                new MarkTrackAsFailedArguments(message.TrackId));

            if (!string.IsNullOrWhiteSpace(message.Bucket) && !string.IsNullOrWhiteSpace(message.PictureKey))
            {
                builder.AddActivity(
                    ActivityNames.RemoveTrackOriginalPicture,
                    EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                    new RemoveFileFromBucketArguments(message.Bucket, message.PictureKey));
            }

            if (!string.IsNullOrWhiteSpace(message.Bucket) && !string.IsNullOrWhiteSpace(message.AudioKey))
            {
                builder.AddActivity(
                    ActivityNames.RemoveTrackOriginalAudio,
                    EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                    new RemoveFileFromBucketArguments(message.Bucket, message.AudioKey));
            }

            await builder.Build().Execute(context, context, context.CancellationToken);
        }
    }
}
