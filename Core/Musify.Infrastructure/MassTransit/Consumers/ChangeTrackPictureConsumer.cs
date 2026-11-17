using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class ChangeTrackPictureConsumer(
        PictureWorkflowRoutingSlipBuilder routingSlipBuilder)
        : IConsumer<ChangeTrackPictureEvent>
    {
        public async Task Consume(ConsumeContext<ChangeTrackPictureEvent> consumeContext)
        {
            var routingSlip = routingSlipBuilder
                .Build(consumeContext.Message, consumeContext.CorrelationId)
                .Build();

            await routingSlip.Execute(consumeContext, consumeContext, consumeContext.CancellationToken);
        }
    }
}
