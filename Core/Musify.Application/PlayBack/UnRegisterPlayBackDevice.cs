using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared.Results;

namespace Musify.Application.PlayBack
{
    public union UnregisterPlayBackDeviceResult(Success) : IAppResult<Success>;

    public record UnregisterPlayBackDeviceCommand(long UserId, Guid DeviceId)
        : ICommand<UnregisterPlayBackDeviceResult>;

    public class UnregisterPlayBackDeviceCommandHandler(IDatabase database, IEventBus eventBus)
        : ICommandHandler<UnregisterPlayBackDeviceCommand, UnregisterPlayBackDeviceResult>
    {
        public async ValueTask<UnregisterPlayBackDeviceResult> Handle(
            UnregisterPlayBackDeviceCommand command,
            CancellationToken cancellationToken)
        {
            var device = await database.PlayBackDevices.SingleOrDefaultAsync(
                device => device.UserId == command.UserId && device.DeviceId == command.DeviceId,
                cancellationToken);

            if (device == null)
                return new Success();

            database.PlayBackDevices.Remove(device);
            await eventBus.PublishAsync(new PlayBackDevicesChangedEvent(command.UserId), cancellationToken);
            await database.SaveChangesAsync(cancellationToken);

            return new Success();
        }
    }
}
