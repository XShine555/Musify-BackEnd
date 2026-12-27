using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    /// <summary>Deletes the audio that a failed workflow left behind. A folder that a track names is in use and is kept.</summary>
    public class DeleteTrackAudioConsumer(
        IDatabase database,
        IStorageService storageService,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration,
        ILogger<DeleteTrackAudioConsumer> logger)
        : IConsumer<DeleteTrackAudioEvent>
    {
        public async Task Consume(ConsumeContext<DeleteTrackAudioEvent> context)
        {
            var folderName = context.Message.FolderName;
            // Without a name the key would be the folder that holds the audio of every track.
            ArgumentException.ThrowIfNullOrWhiteSpace(folderName);

            var isInUse = await database.Tracks
                .AnyAsync(track => track.Audio.FolderName == folderName, context.CancellationToken);
            if (isInUse)
                return;

            var folderKey = trackConfiguration.Routes.BuildProcessedAudioPath(folderName);
            await storageService.RemoveFolderAsync(storageConfiguration.Bucket, folderKey, context.CancellationToken);
            logger.LogInformation("Deleted unused audio folder {FolderKey}", folderKey);
        }
    }
}
