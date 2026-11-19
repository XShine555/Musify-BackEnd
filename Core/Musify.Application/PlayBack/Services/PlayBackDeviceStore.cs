using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Domain.Entities.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackDeviceStore(IDatabase database, PlayBackConfiguration configuration, TimeProvider timeProvider)
    {
        public DateTime GetOnlineThreshold(DateTime now) => now.AddSeconds(-configuration.DevicePresenceSeconds);

        public bool IsOnline(PlayBackDevice device, DateTime now) => device.LastSeenAt >= GetOnlineThreshold(now);

        public Task<bool> IsOnlineAsync(long userId, Guid deviceId, CancellationToken cancellationToken)
        {
            var threshold = GetOnlineThreshold(timeProvider.GetUtcNow().UtcDateTime);

            return database.PlayBackDevices
                .AsNoTracking()
                .AnyAsync(device => device.UserId == userId
                    && device.DeviceId == deviceId
                    && device.LastSeenAt >= threshold,
                    cancellationToken);
        }

        public Task<List<PlayBackDevice>> ListOnlineAsync(long userId, CancellationToken cancellationToken)
        {
            var threshold = GetOnlineThreshold(timeProvider.GetUtcNow().UtcDateTime);

            return database.PlayBackDevices
                .AsNoTracking()
                .Where(device => device.UserId == userId && device.LastSeenAt >= threshold)
                .OrderBy(device => device.ConnectedAt)
                .ThenBy(device => device.DeviceId)
                .ToListAsync(cancellationToken);
        }
    }
}
