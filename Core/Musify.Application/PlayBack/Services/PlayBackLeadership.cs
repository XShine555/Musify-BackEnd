using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Domain.Entities.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackLeadership(
        IDatabase database,
        PlayBackDeviceStore deviceStore,
        IEventBus eventBus,
        TimeProvider timeProvider)
    {
        public async Task PromoteIfLeaderIsUnavailableAsync(
            long userId,
            Guid candidateDeviceId,
            CancellationToken cancellationToken)
        {
            var session = await database.PlayBackSessions.SingleOrDefaultAsync(
                session => session.UserId == userId,
                cancellationToken);

            if (session == null)
            {
                session = new PlayBackSession { UserId = userId };
                database.PlayBackSessions.Add(session);
                await PromoteAsync(session, candidateDeviceId, cancellationToken);
                return;
            }

            if (session.ActiveDeviceId == candidateDeviceId)
                return;

            if (session.ActiveDeviceId != null
                && await deviceStore.IsOnlineAsync(userId, session.ActiveDeviceId.Value, cancellationToken))
                return;

            await PromoteAsync(session, candidateDeviceId, cancellationToken);
        }

        public async Task PromoteReplacementAsync(
            long userId,
            Guid leavingDeviceId,
            CancellationToken cancellationToken)
        {
            var session = await database.PlayBackSessions.SingleOrDefaultAsync(
                session => session.UserId == userId,
                cancellationToken);

            if (session == null || session.ActiveDeviceId != leavingDeviceId)
                return;

            var onlineDevices = await deviceStore.ListOnlineAsync(userId, cancellationToken);
            var replacement = onlineDevices
                .Where(device => device.DeviceId != leavingDeviceId)
                .OrderByDescending(device => device.ConnectedAt)
                .FirstOrDefault();

            if (replacement == null)
                return;

            await PromoteAsync(session, replacement.DeviceId, cancellationToken);
        }

        async Task PromoteAsync(PlayBackSession session, Guid deviceId, CancellationToken cancellationToken)
        {
            session.ActiveDeviceId = deviceId;
            session.IsPlaying = false;
            session.PositionRevision++;
            session.Version++;
            session.UpdatedAt = timeProvider.GetUtcNow().UtcDateTime;

            await eventBus.PublishAsync(new PlayBackTrackChangedEvent(session.UserId, session.Version), cancellationToken);
            await eventBus.PublishAsync(new PlayBackDevicesChangedEvent(session.UserId), cancellationToken);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is DbUpdateConcurrencyException
                || (exception is DbUpdateException updateException && database.IsUniqueConstraintViolation(updateException)))
            {
                // A playback command changed the session first. The next device heartbeat evaluates the leader again.
            }
        }
    }
}
