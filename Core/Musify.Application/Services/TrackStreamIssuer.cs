using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Listening;

namespace Musify.Application.Services
{
    public sealed class TrackStreamIssuer(
        IDatabase database,
        IStreamTicketService ticketService,
        TrackConfiguration trackConfiguration,
        StreamGatewayConfiguration streamGatewayConfiguration,
        PlayBackConfiguration playbackConfiguration,
        TimeProvider timeProvider)
    {
        public async Task<TrackStreamResponse> IssueAsync(
            Guid trackId,
            string audioFolderName,
            long? userId,
            CancellationToken cancellationToken)
        {
            var folderPath = trackConfiguration.Routes.BuildProcessedAudioPath(audioFolderName);
            var keyPrefix = $"{folderPath}/";

            var maxBytes = AnonymousFragmentBytes(userId);
            var ticket = ticketService.IssueTicket(userId, keyPrefix, maxBytes);

            var manifestUrl = string.Join('/',
                streamGatewayConfiguration.PublicBaseUrl.TrimEnd('/'),
                "media",
                folderPath,
                streamGatewayConfiguration.AudioFileName);

            Guid? listenId = null;
            if (userId.HasValue)
            {
                var newListeningHistory = new ListeningHistory
                {
                    ListenedAt = timeProvider.GetUtcNow().UtcDateTime,
                    UserId = userId.Value,
                    TrackId = trackId,
                };
                await database.ListeningHistories.AddAsync(newListeningHistory, cancellationToken);
                await database.SaveChangesAsync(cancellationToken);
                listenId = newListeningHistory.Id;
            }

            int? previewDurationSeconds = null;
            if (!userId.HasValue && playbackConfiguration.AnonymousFragmentSeconds > 0)
            {
                previewDurationSeconds = playbackConfiguration.AnonymousFragmentSeconds;
            }

            return new TrackStreamResponse(manifestUrl, ticket.Token, ticket.ExpiresInSeconds, listenId, previewDurationSeconds);
        }

        long? AnonymousFragmentBytes(long? userId)
        {
            if (userId != null || playbackConfiguration.AnonymousFragmentSeconds <= 0)
                return null;

            return (long)playbackConfiguration.AnonymousFragmentSeconds * playbackConfiguration.EstimatedAudioBytesPerSecond;
        }
    }
}
