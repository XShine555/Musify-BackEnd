using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class UpdateTrackPictureSourceConsumer(
        IBus bus,
        TrackPictureSourceRoutingSlipBuilder routingSlipBuilder)
        : IConsumer<UpdateTrackPictureSourceEvent>
    {
        public async Task Consume(ConsumeContext<UpdateTrackPictureSourceEvent> consumeContext)
        {
            var routingSlip = routingSlipBuilder
                .Build(consumeContext.Message, consumeContext.CorrelationId)
                .Build();

            await bus.Execute(routingSlip);
        }
    }
}
