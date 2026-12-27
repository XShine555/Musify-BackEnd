using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack.Services;
using Musify.Application.Shared.Results;

namespace Musify.Application.PlayBack
{
    public union UnregisterPlayBackDeviceResult(Success);

    public record UnregisterPlayBackDeviceCommand(long UserId, Guid DeviceId)
        : ICommand<UnregisterPlayBackDeviceResult>;

    public class UnregisterPlayBackDeviceCommandHandler(IDatabase database, PlayBackLeadership leadership, IEventBus eventBus)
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

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // The request that removed the device also promotes its replacement.
                return new Success();
            }

            await leadership.PromoteReplacementAsync(command.UserId, command.DeviceId, cancellationToken);

            return new Success();
        }
    }
}
