using System.Globalization;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;

namespace Musify.Application.Tracks
{
    public union GetTrackStreamResult(TrackStreamResponse, NotFound, Conflict, Unauthorized) : IAppResult<TrackStreamResponse>;

    public record GetTrackStreamQuery(Guid TrackId, long? UserId)
        : IQuery<GetTrackStreamResult>;

    public class GetTrackStreamQueryHandler(
        IDatabase database,
        TrackStreamIssuer streamIssuer,
        PlayBackConfiguration playbackConfiguration,
        ILogger<GetTrackStreamQueryHandler> logger)
        : IQueryHandler<GetTrackStreamQuery, GetTrackStreamResult>
    {
        public async ValueTask<GetTrackStreamResult> Handle(GetTrackStreamQuery request, CancellationToken cancellationToken)
        {
            if (request.UserId == null && !playbackConfiguration.AllowAnonymousListening)
            {
                return new Unauthorized("Sign in to stream music, or ask an administrator to enable anonymous listening.");
            }

            var track = await database.Tracks.AsNoTracking()
                .Where(t => t.Id == request.TrackId && t.LifeCycleStatus == Musify.Domain.ValueObjects.LifeCycleStatus.Active)
                .Select(t => new { t.Id, t.Audio })
                .SingleOrDefaultAsync(cancellationToken);

            if (track == null)
                return new NotFound($"Track {request.TrackId} not found");

            if (!track.Audio.IsProcessed)
            {
                logger.LogInformation("Stream requested for track {TrackId} but audio is not ready", request.TrackId);
                return new Conflict("Track audio is not available for streaming yet.");
            }

            var response = await streamIssuer.IssueAsync(track.Id, track.Audio.FolderName, request.UserId, cancellationToken);

            logger.LogInformation("Issued stream ticket for track {TrackId} to user {UserId}", request.TrackId, request.UserId?.ToString(CultureInfo.InvariantCulture) ?? "(anonymous)");

            return response;
        }
    }
}
