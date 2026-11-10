using MassTransit;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Arguments;

namespace Musify.Infrastructure.MassTransit.Activities.Audio
{
    internal class GenerateAudioWorkflowPathsActivity(IDatabase database)
        : IExecuteActivity<GenerateAudioWorkflowPathsArguments>
    {
        public const string ExecuteEndpointName = "generate-audio-workflow-paths";

        public async Task<ExecutionResult> Execute(ExecuteContext<GenerateAudioWorkflowPathsArguments> executeContext)
        {
            var arguments = executeContext.Arguments;
            var track = await database.Tracks.SingleOrDefaultAsync(
                track => track.Id == arguments.TrackId,
                executeContext.CancellationToken);

            if (track == null)
            {
                throw new InvalidOperationException($"Track with ID {arguments.TrackId} not found.");
            }

            var workingDirectory = Path.Combine(arguments.TemporaryRootDirectory, executeContext.TrackingNumber.ToString());
            var sourceFilePath = Path.Combine(workingDirectory, Path.GetFileName(arguments.SourceKey));

            Directory.CreateDirectory(workingDirectory);

            track.Audio.TranscodeStatus = ProcessingStatus.Processing;
            await database.SaveChangesAsync(executeContext.CancellationToken);

            return executeContext.CompletedWithVariables(new Dictionary<string, object>
            {
                [RoutingSlipVariableNames.Workflow.TemporalDirectory] = workingDirectory,
                [RoutingSlipVariableNames.Audio.SourceFilePath] = sourceFilePath,
                [RoutingSlipVariableNames.Audio.TranscodedDirectory] = workingDirectory
            });
        }
    }
}
