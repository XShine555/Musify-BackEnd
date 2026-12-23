using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack
{
    public union RegisterPlayBackDeviceResult(Success, ValidationFailed);

    public record RegisterPlayBackDeviceCommand(
        long UserId,
        Guid DeviceId,
        string Name,
        PlayBackDeviceType Type)
        : ICommand<RegisterPlayBackDeviceResult>;

    public class RegisterPlayBackDeviceCommandHandler(
        IDatabase database,
        PlayBackDeviceStore deviceStore,
        PlayBackLeadership leadership,
        IEventBus eventBus,
        TimeProvider timeProvider)
        : ICommandHandler<RegisterPlayBackDeviceCommand, RegisterPlayBackDeviceResult>
    {
        public async ValueTask<RegisterPlayBackDeviceResult> Handle(
            RegisterPlayBackDeviceCommand command,
            CancellationToken cancellationToken)
        {
            var validation = Validate(command, out var name);
            if (validation is ValidationFailed validationFailed)
                return validationFailed;

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var device = await database.PlayBackDevices.SingleOrDefaultAsync(
                device => device.UserId == command.UserId && device.DeviceId == command.DeviceId,
                cancellationToken);

            var hasVisibleChange = device == null
                || !deviceStore.IsOnline(device, now)
                || device.Name != name
                || device.Type != command.Type;

            if (device == null)
            {
                database.PlayBackDevices.Add(new PlayBackDevice
                {
                    UserId = command.UserId,
                    DeviceId = command.DeviceId,
                    Name = name,
                    Type = command.Type,
                    ConnectedAt = now,
                    LastSeenAt = now
                });
            }
            else
            {
                if (!deviceStore.IsOnline(device, now))
                    device.ConnectedAt = now;

                device.Name = name;
                device.Type = command.Type;
                device.LastSeenAt = now;
            }

            if (hasVisibleChange)
            {
                await eventBus.PublishAsync(new PlayBackDevicesChangedEvent(command.UserId), cancellationToken);
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (database.IsUniqueConstraintViolation(exception))
            {
                // A concurrent registration of the same device inserted the row and published the change.
                return new Success();
            }

            await leadership.PromoteIfLeaderIsUnavailableAsync(command.UserId, command.DeviceId, cancellationToken);

            return new Success();
        }

        static RegisterPlayBackDeviceResult Validate(RegisterPlayBackDeviceCommand command, out string name)
        {
            name = command.Name.Trim();

            if (command.DeviceId == Guid.Empty)
                return new ValidationFailed("A device ID is required.");

            if (name.Length == 0 || name.Length > PlayBackDevice.NameMaxLength)
            {
                return new ValidationFailed($"A device name of 1 to {PlayBackDevice.NameMaxLength} characters is required.");
            }

            if (!Enum.IsDefined(command.Type) || command.Type == PlayBackDeviceType.None)
            {
                return new ValidationFailed("A supported device type is required.");
            }

            return new Success();
        }
    }
}
