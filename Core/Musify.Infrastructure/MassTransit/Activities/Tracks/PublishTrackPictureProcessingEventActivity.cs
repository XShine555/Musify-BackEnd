using MassTransit;
using Microsoft.Extensions.Logging;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.Activities.Tracks
{
    internal class PublishTrackPictureProcessingEventActivity(
        IPublishEndpoint publishEndpoint,
        ILogger<PublishTrackPictureProcessingEventActivity> logger)
        : IExecuteActivity<PublishTrackPictureProcessingEventArguments>
    {
        public const string ExecuteEndpointName = "publish-track-picture-processing-event";

        public async Task<ExecutionResult> Execute(ExecuteContext<PublishTrackPictureProcessingEventArguments> executeContext)
        {
            var arguments = executeContext.Arguments;
            await publishEndpoint.Publish(
                new UpdateTrackPictureEvent(
                    arguments.TrackId,
                    arguments.Bucket,
                    arguments.FinalPictureKey,
                    arguments.Small,
                    arguments.Medium,
                    arguments.Large),
                executeContext.CancellationToken);

            logger.LogInformation("Published picture processing event for track {TrackId}", arguments.TrackId);
            return executeContext.Completed();
        }
    }
}
