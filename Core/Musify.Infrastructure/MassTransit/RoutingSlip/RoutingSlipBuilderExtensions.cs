using MassTransit;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Activities.UploadIntents;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.RoutingSlip
{
    static class RoutingSlipBuilderExtensions
    {
        /// <summary>Copies an accepted upload from the temporary folder to its final key.</summary>
        internal static void AddCopyUpload(
            this RoutingSlipBuilder builder,
            string activityName,
            string bucket,
            string sourceKey,
            string destinationKey) =>
            builder.AddActivity(
                activityName,
                EndpointHelper.BuildExecuteActivityUri(CopyFileInBucketActivity.ExecuteEndpointName),
                new CopyFileInBucketArguments(bucket, sourceKey, bucket, destinationKey));

        internal static void AddConsumeUploadIntents(this RoutingSlipBuilder builder, params Guid[] intentIds) =>
            builder.AddActivity(
                ActivityNames.ConsumeUploadIntents,
                EndpointHelper.BuildExecuteActivityUri(ConsumeUploadIntentsActivity.ExecuteEndpointName),
                new ConsumeUploadIntentsArguments(intentIds));
    }
}
