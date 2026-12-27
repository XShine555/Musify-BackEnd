using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Musify.Application.Contracts;

namespace Musify.Infrastructure.MassTransit
{
    /// <summary>
    /// A database and a publisher that stores its events in it, so saving the change saves the events too. An activity
    /// needs it because, unlike a consumer, it does not share the transaction of the outbox of its endpoint: a crash
    /// after its own save would lose the event for good.
    /// </summary>
    sealed class OutboxScope(IServiceScopeFactory scopeFactory) : IAsyncDisposable
    {
        readonly AsyncServiceScope _scope = scopeFactory.CreateAsyncScope();

        public IDatabase Database => _scope.ServiceProvider.GetRequiredService<IDatabase>();

        public IPublishEndpoint PublishEndpoint => _scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();

        public ValueTask DisposeAsync() => _scope.DisposeAsync();
    }
}
