using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;

namespace Musify.Infrastructure.MassTransit.Consumers
{
    public class DeletePlayListConsumer(
        DeletePlayListRoutingSlipBuilder routingSlipBuilder)
        : IConsumer<DeletePlayListEvent>
    {
        public async Task Consume(ConsumeContext<DeletePlayListEvent> consumeContext)
        {
            var routingSlip = (await routingSlipBuilder
                    .BuildAsync(
                        consumeContext.Message.PlayListId,
                        consumeContext.Message.UserId,
                        consumeContext.CorrelationId,
                        consumeContext.CancellationToken))
                .Build();

            await routingSlip.Execute(consumeContext, consumeContext, consumeContext.CancellationToken);
        }
    }
}
