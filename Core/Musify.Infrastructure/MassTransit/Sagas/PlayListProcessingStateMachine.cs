using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;

namespace Musify.Infrastructure.MassTransit.Sagas
{
    public sealed class PlayListProcessingStateMachine : MassTransitStateMachine<PlayListProcessingState>
    {
        public State Processing { get; private set; } = null!;

        public State Failed { get; private set; } = null!;

        public Event<CreatePlayListResourcesEvent> ProcessingStarted { get; private set; } = null!;

        public Event<PlayListPictureProcessed> PictureProcessed { get; private set; } = null!;

        public Event<PlayListPictureProcessingFailed> PictureFailed { get; private set; } = null!;

        public PlayListProcessingStateMachine(PlayListPictureSourceRoutingSlipBuilder routingSlipBuilder, TimeProvider timeProvider)
        {
            InstanceState(state => state.CurrentState);

            Event(() => ProcessingStarted, config => config.CorrelateById(context => context.Message.PlayListId));
            Event(() => PictureProcessed, config => config.CorrelateById(context => context.Message.PlayListId));
            Event(() => PictureFailed, config => config.CorrelateById(context => context.Message.PlayListId));

            Initially(
                When(ProcessingStarted)
                    .Then(context =>
                    {
                        context.Saga.CreatedAt = timeProvider.GetUtcNow().UtcDateTime;
                        context.Saga.UpdatedAt = timeProvider.GetUtcNow().UtcDateTime;
                        context.Saga.Bucket = context.Message.Bucket;
                        context.Saga.PictureKey = context.Message.PictureDestinationKey;
                    })
                    .ThenAsync(context =>
                    {
                        var routingSlip = routingSlipBuilder.Build(context.Message, context.CorrelationId).Build();
                        return routingSlip.Execute(context, context, context.CancellationToken);
                    })
                    .TransitionTo(Processing));

            During(Processing,
                Ignore(ProcessingStarted),
                When(PictureProcessed).Finalize(),
                When(PictureFailed)
                    .Then(context => context.Saga.UpdatedAt = timeProvider.GetUtcNow().UtcDateTime)
                    .TransitionTo(Failed)
                    .Publish(context => new PlayListProcessingFailed(
                        context.Saga.CorrelationId,
                        context.Saga.Bucket,
                        context.Saga.PictureKey)));

            During(Failed,
                Ignore(ProcessingStarted),
                Ignore(PictureProcessed),
                Ignore(PictureFailed));

            SetCompletedWhenFinalized();
        }
    }
}
