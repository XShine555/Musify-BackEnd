using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack.Services;
using Musify.Application.Shared.Results;

namespace Musify.Application.PlayBack
{
    public union RefreshPlayBackDevicePresenceResult(Success, NotFound);

    public record RefreshPlayBackDevicePresenceCommand(long UserId, Guid DeviceId)
        : ICommand<RefreshPlayBackDevicePresenceResult>;

    public class RefreshPlayBackDevicePresenceCommandHandler(
        IDatabase database,
        PlayBackDeviceStore deviceStore,
        PlayBackLeadership leadership,
        IEventBus eventBus,
        TimeProvider timeProvider)
        : ICommandHandler<RefreshPlayBackDevicePresenceCommand, RefreshPlayBackDevicePresenceResult>
    {
        public async ValueTask<RefreshPlayBackDevicePresenceResult> Handle(
            RefreshPlayBackDevicePresenceCommand command,
            CancellationToken cancellationToken)
        {
            var now = timeProvider.GetUtcNow().UtcDateTime;
            var device = await database.PlayBackDevices.SingleOrDefaultAsync(
                device => device.UserId == command.UserId && device.DeviceId == command.DeviceId,
                cancellationToken);

            if (device == null)
                return new NotFound("The device is not registered.");

            if (!deviceStore.IsOnline(device, now))
            {
                device.ConnectedAt = now;
                await eventBus.PublishAsync(new PlayBackDevicesChangedEvent(command.UserId), cancellationToken);
            }

            device.LastSeenAt = now;
            await database.SaveChangesAsync(cancellationToken);
            await leadership.PromoteIfLeaderIsUnavailableAsync(command.UserId, command.DeviceId, cancellationToken);

            return new Success();
        }
    }
}
