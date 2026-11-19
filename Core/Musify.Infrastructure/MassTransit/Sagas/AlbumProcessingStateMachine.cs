using MassTransit;
using Musify.Application.Events;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;

namespace Musify.Infrastructure.MassTransit.Sagas
{
    public sealed class AlbumProcessingStateMachine : MassTransitStateMachine<AlbumProcessingState>
    {
        public State Processing { get; private set; } = null!;

        public State Failed { get; private set; } = null!;

        public Event<CreateAlbumResourcesEvent> ProcessingStarted { get; private set; } = null!;

        public Event<AlbumPictureProcessed> PictureProcessed { get; private set; } = null!;

        public Event<AlbumPictureProcessingFailed> PictureFailed { get; private set; } = null!;

        public AlbumProcessingStateMachine(AlbumPictureSourceRoutingSlipBuilder routingSlipBuilder, TimeProvider timeProvider)
        {
            InstanceState(state => state.CurrentState);

            Event(() => ProcessingStarted, config => config.CorrelateById(context => context.Message.AlbumId));
            Event(() => PictureProcessed, config => config.CorrelateById(context => context.Message.AlbumId));
            Event(() => PictureFailed, config => config.CorrelateById(context => context.Message.AlbumId));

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
                    .Publish(context => new AlbumProcessingFailed(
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
