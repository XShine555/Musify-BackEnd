using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class ChangePlayListPictureSourceConsumer(
        PlayListPictureSourceRoutingSlipBuilder routingSlipBuilder)
        : IConsumer<ChangePlayListPictureSourceEvent>
    {
        public async Task Consume(ConsumeContext<ChangePlayListPictureSourceEvent> consumeContext)
        {
            var routingSlip = routingSlipBuilder
                .Build(consumeContext.Message, consumeContext.CorrelationId)
                .Build();

            await routingSlip.Execute(consumeContext, consumeContext, consumeContext.CancellationToken);
        }
    }
}
