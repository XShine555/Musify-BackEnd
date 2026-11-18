using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Domain.ValueObjects;
using NSubstitute;

namespace Musify.Application.Tests.TestSupport
{
    public static class ConcurrentIntentChange
    {
        /// <summary>
        /// Makes publishing the event change every upload intent row behind the handler's back,
        /// after the handler loaded the intent and before it saves.
        /// </summary>
        public static void ChangeStatusOnPublish<TEvent>(IEventBus eventBus, TestDatabase database, UploadIntentStatus newStatus)
            where TEvent : class
        {
            eventBus
                .When(bus => bus.PublishAsync(Arg.Any<TEvent>(), Arg.Any<CancellationToken>()))
                .Do(_ => database.UploadIntents.ExecuteUpdate(updates => updates
                    .SetProperty(stored => stored.Status, newStatus)
                    .SetProperty(stored => stored.Version, stored => stored.Version + 1)));
        }

        public static void DeleteOnPublish<TEvent>(IEventBus eventBus, TestDatabase database)
            where TEvent : class
        {
            eventBus
                .When(bus => bus.PublishAsync(Arg.Any<TEvent>(), Arg.Any<CancellationToken>()))
                .Do(_ => database.UploadIntents.ExecuteDelete());
        }
    }
}
