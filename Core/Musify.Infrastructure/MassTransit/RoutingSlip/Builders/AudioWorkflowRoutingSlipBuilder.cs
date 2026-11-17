using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit.Activities.Audio;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.RoutingSlip.Builders
{
    public class AudioWorkflowRoutingSlipBuilder(WorkerConfiguration workerConfiguration)
    {
        public RoutingSlipBuilder Build(ChangeTrackAudioEvent message, Guid? correlationId)
        {
            var routingSlipBuilder = RoutingSlipBuilderFactory.Create(correlationId);

            routingSlipBuilder.AddActivity(
                ActivityNames.GenerateAudioWorkflowPaths,
                EndpointHelper.BuildExecuteActivityUri(GenerateAudioWorkflowPathsActivity.ExecuteEndpointName),
                new GenerateAudioWorkflowPathsArguments(
                    message.TrackId,
                    workerConfiguration.Routes.TemporaryFilesDirectory,
                    message.SourceKey));

            routingSlipBuilder.AddActivity(
                ActivityNames.DownloadFile,
                EndpointHelper.BuildExecuteActivityUri(DownloadFileFromBucketActivity.ExecuteEndpointName),
                new DownloadFileFromBucketArguments(
                    message.SourceBucket,
                    message.SourceKey,
                    RoutingSlipVariableNames.Audio.SourceFilePath));

            routingSlipBuilder.AddActivity(
                ActivityNames.TranscodeAudio,
                EndpointHelper.BuildExecuteActivityUri(TranscodeAudioActivity.ExecuteEndpointName),
                new TranscodeAudioArguments(
                    message.TrackId,
                    RoutingSlipVariableNames.Audio.SourceFilePath,
                    RoutingSlipVariableNames.Workflow.TemporalDirectory));

            routingSlipBuilder.AddActivity(
                ActivityNames.TransferFiles,
                EndpointHelper.BuildExecuteActivityUri(TransferFilesToBucketActivity.ExecuteEndpointName),
                new TransferFilesToBucketArguments(
                    message.DestinationBucket,
                    RoutingSlipVariableNames.Audio.TranscodedDirectory,
                    message.DestinationFolderKey));

            routingSlipBuilder.AddActivity(
                ActivityNames.ChangeTrackAudio,
                EndpointHelper.BuildExecuteActivityUri(ChangeTrackAudioActivity.ExecuteEndpointName),
                new ChangeTrackAudioArguments(
                    message.TrackId,
                    message.DestinationFolderKey,
                    RoutingSlipVariableNames.Audio.DurationSeconds));

            RoutingSlipBuilderFactory.AddProcessingFailureSubscription(
                routingSlipBuilder,
                message.TrackId,
                ProcessingWorkflowKind.TrackAudio);

            return routingSlipBuilder;
        }
    }
}
