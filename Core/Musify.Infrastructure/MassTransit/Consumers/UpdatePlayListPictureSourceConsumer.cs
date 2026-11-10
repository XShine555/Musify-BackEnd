using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class UpdatePlayListPictureSourceConsumer(
        PlayListPictureSourceRoutingSlipBuilder routingSlipBuilder)
        : IConsumer<UpdatePlayListPictureSourceEvent>
    {
        public async Task Consume(ConsumeContext<UpdatePlayListPictureSourceEvent> consumeContext)
        {
            var routingSlip = routingSlipBuilder
                .Build(consumeContext.Message, consumeContext.CorrelationId)
                .Build();

            await routingSlip.Execute(consumeContext, consumeContext, consumeContext.CancellationToken);
        }
    }
}
