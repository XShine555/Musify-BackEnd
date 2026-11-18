using ErrorOr;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;

namespace Musify.Application.PlayBack
{
    public record UnregisterPlayBackDeviceCommand(long UserId, Guid DeviceId)
        : ICommand<ErrorOr<Success>>;

    public class UnregisterPlayBackDeviceCommandHandler(IDatabase database, IEventBus eventBus)
        : ICommandHandler<UnregisterPlayBackDeviceCommand, ErrorOr<Success>>
    {
        public async ValueTask<ErrorOr<Success>> Handle(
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
