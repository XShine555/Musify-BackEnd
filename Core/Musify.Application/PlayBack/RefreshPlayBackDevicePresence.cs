using ErrorOr;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack.Services;

namespace Musify.Application.PlayBack
{
    public record RefreshPlayBackDevicePresenceCommand(long UserId, Guid DeviceId)
        : ICommand<ErrorOr<Success>>;

    public class RefreshPlayBackDevicePresenceCommandHandler(
        IDatabase database,
        PlayBackDeviceStore deviceStore,
        IEventBus eventBus,
        TimeProvider timeProvider)
        : ICommandHandler<RefreshPlayBackDevicePresenceCommand, ErrorOr<Success>>
    {
        public async ValueTask<ErrorOr<Success>> Handle(
            RefreshPlayBackDevicePresenceCommand command,
            CancellationToken cancellationToken)
        {
            var now = timeProvider.GetUtcNow().UtcDateTime;
            var device = await database.PlayBackDevices.SingleOrDefaultAsync(
                device => device.UserId == command.UserId && device.DeviceId == command.DeviceId,
                cancellationToken);

            if (device == null)
                return Error.NotFound(description: "The device is not registered.");

            if (!deviceStore.IsOnline(device, now))
            {
                device.ConnectedAt = now;
                await eventBus.PublishAsync(new PlayBackDevicesChangedEvent(command.UserId), cancellationToken);
            }

            device.LastSeenAt = now;
            await database.SaveChangesAsync(cancellationToken);

            return new Success();
        }
    }
}
