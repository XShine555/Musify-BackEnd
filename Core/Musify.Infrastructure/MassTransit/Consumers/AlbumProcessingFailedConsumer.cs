using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.Activities.Albums;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.RoutingSlip;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class AlbumProcessingFailedConsumer : IConsumer<AlbumProcessingFailed>
    {
        public async Task Consume(ConsumeContext<AlbumProcessingFailed> context)
        {
            var message = context.Message;

            var builder = RoutingSlipBuilderFactory.Create(context.CorrelationId);

            builder.AddActivity(
                ActivityNames.MarkAlbumAsFailed,
                EndpointHelper.BuildExecuteActivityUri(MarkAlbumAsFailedActivity.ExecuteEndpointName),
                new MarkAlbumAsFailedArguments(message.AlbumId));

            if (!string.IsNullOrWhiteSpace(message.Bucket) && !string.IsNullOrWhiteSpace(message.PictureKey))
            {
                builder.AddActivity(
                    ActivityNames.RemoveAlbumOriginalPicture,
                    EndpointHelper.BuildExecuteActivityUri(RemoveFileFromBucketActivity.ExecuteEndpointName),
                    new RemoveFileFromBucketArguments(message.Bucket, message.PictureKey));
            }

            await builder.Build().Execute(context, context, context.CancellationToken);
        }
    }
}
