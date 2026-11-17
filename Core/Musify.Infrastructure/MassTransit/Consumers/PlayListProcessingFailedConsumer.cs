using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Activities.PlayLists;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.RoutingSlip;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class PlayListProcessingFailedConsumer : IConsumer<PlayListProcessingFailed>
    {
        public async Task Consume(ConsumeContext<PlayListProcessingFailed> context)
        {
            var message = context.Message;

            var builder = RoutingSlipBuilderFactory.Create(context.CorrelationId);

            builder.AddActivity(
                ActivityNames.MarkPlayListAsFailed,
                EndpointHelper.BuildExecuteActivityUri(MarkPlayListAsFailedActivity.ExecuteEndpointName),
                new MarkPlayListAsFailedArguments(message.PlayListId));

            if (!string.IsNullOrWhiteSpace(message.Bucket) && !string.IsNullOrWhiteSpace(message.PictureKey))
            {
                builder.AddActivity(
                    ActivityNames.RemovePlayListOriginalPicture,
                    EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                    new RemoveFileFromBucketArguments(message.Bucket, message.PictureKey));
            }

            await builder.Build().Execute(context, context, context.CancellationToken);
        }
    }
}
