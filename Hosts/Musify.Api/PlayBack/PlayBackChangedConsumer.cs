using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Musify.Application.Events;

namespace Musify.Api.PlayBack
{
    public sealed class PlayBackChangedConsumer(IHubContext<PlayBackHub> hubContext)
        : IConsumer<PlayBackTrackChangedEvent>
    {
        public Task Consume(ConsumeContext<PlayBackTrackChangedEvent> context)
        {
            return hubContext.Clients
                .Group(PlayBackHub.UserGroup(context.Message.UserId))
                .SendAsync("QueueChanged", context.Message.Version, context.CancellationToken);
        }
    }
}
