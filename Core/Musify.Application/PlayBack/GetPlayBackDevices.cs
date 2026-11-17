using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;

namespace Musify.Application.PlayBack
{
    public record GetPlayBackDevicesQuery(long UserId) : IQuery<IReadOnlyList<PlayBackDeviceInfo>>;

    public class GetPlayBackDevicesQueryHandler(IDatabase database, PlayBackDeviceStore deviceStore)
        : IQueryHandler<GetPlayBackDevicesQuery, IReadOnlyList<PlayBackDeviceInfo>>
    {
        public async ValueTask<IReadOnlyList<PlayBackDeviceInfo>> Handle(
            GetPlayBackDevicesQuery query,
            CancellationToken cancellationToken)
        {
            var devices = await deviceStore.ListOnlineAsync(query.UserId, cancellationToken);

            var activeDeviceId = await database.PlayBackSessions
                .AsNoTracking()
                .Where(session => session.UserId == query.UserId)
                .Select(session => session.ActiveDeviceId)
                .SingleOrDefaultAsync(cancellationToken);

            return devices
                .Select(device => new PlayBackDeviceInfo(
                    device.DeviceId,
                    device.Name,
                    device.Type,
                    IsActive: activeDeviceId == device.DeviceId))
                .ToArray();
        }
    }
}
