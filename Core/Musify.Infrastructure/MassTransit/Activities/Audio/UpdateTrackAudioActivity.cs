using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Logs;

namespace Musify.Infrastructure.MassTransit.Activities.Audio
{
    internal class UpdateTrackAudioActivity(
        IDatabase database,
        IPublishEndpoint publishEndpoint,
        ILogger<UpdateTrackAudioActivity> logger)
        : IActivity<UpdateTrackAudioArguments, UpdateTrackAudioLog>
    {
        public const string ExecuteEndpointName = "update-track-audio";

        public async Task<ExecutionResult> Execute(ExecuteContext<UpdateTrackAudioArguments> executeContext)
        {
            var arguments = executeContext.Arguments;
            ArgumentException.ThrowIfNullOrWhiteSpace(arguments.AudioFolderKey);

            var durationSeconds = executeContext.GetVariable<double>(arguments.DurationSecondsVariable)
                ?? throw new InvalidOperationException($"Missing routing slip variable {arguments.DurationSecondsVariable}.");

            if (!double.IsFinite(durationSeconds) || durationSeconds < 0)
            {
                throw new InvalidOperationException("The audio duration must be finite and non-negative.");
            }

            var track = await database.Tracks.SingleOrDefaultAsync(
                track => track.Id == arguments.TrackId,
                executeContext.CancellationToken);

            if (track == null)
            {
                throw new InvalidOperationException($"Track with ID {arguments.TrackId} not found.");
            }

            var log = new UpdateTrackAudioLog(
                track.Id,
                track.Audio.FolderName,
                track.DurationSeconds,
                track.Audio.TranscodeStatus);

            track.Audio.FolderName = Path.GetFileName(arguments.AudioFolderKey);
            track.DurationSeconds = durationSeconds;
            track.Audio.TranscodeStatus = ProcessingStatus.Completed;

            await database.SaveChangesAsync(executeContext.CancellationToken);
            await publishEndpoint.Publish(new TrackAudioProcessed(track.Id), executeContext.CancellationToken);

            return executeContext.Completed(log);
        }

        public async Task<CompensationResult> Compensate(CompensateContext<UpdateTrackAudioLog> compensateContext)
        {
            try
            {
                var track = await database.Tracks.SingleOrDefaultAsync(
                    track => track.Id == compensateContext.Log.TrackId,
                    compensateContext.CancellationToken);

                if (track == null)
                {
                    return compensateContext.Compensated();
                }

                track.Audio.FolderName = compensateContext.Log.PreviousAudioFolderName;
                track.DurationSeconds = compensateContext.Log.PreviousDurationSeconds;
                track.Audio.TranscodeStatus = compensateContext.Log.PreviousTranscodeStatus;

                await database.SaveChangesAsync(compensateContext.CancellationToken);

                return compensateContext.Compensated();
            }
            catch (Exception exception) when (!compensateContext.CancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to compensate track {TrackId} audio", compensateContext.Log.TrackId);
                return compensateContext.Failed(exception);
            }
        }
    }
}
