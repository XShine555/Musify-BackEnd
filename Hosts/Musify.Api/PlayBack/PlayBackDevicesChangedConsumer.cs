using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Musify.Application.Events;

namespace Musify.Api.PlayBack
{
    public sealed class PlayBackDevicesChangedConsumer(IHubContext<PlayBackHub> hubContext)
        : IConsumer<PlayBackDevicesChangedEvent>
    {
        public Task Consume(ConsumeContext<PlayBackDevicesChangedEvent> context)
        {
            return hubContext.Clients
                .Group(PlayBackHub.UserGroup(context.Message.UserId))
                .SendAsync("DevicesChanged", context.CancellationToken);
        }
    }
}
