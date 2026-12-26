using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Musify.Application.Tests.TestSupport
{
    public abstract class HandlerTestBase : IAsyncLifetime
    {
        TestDatabase _database = null!;

        TestDatabase _storedData = null!;

        /// <summary>The context the handler uses. It returns tracked entities, even when they were never saved.</summary>
        protected TestDatabase Database => _database;

        /// <summary>What is really stored. Read the outcome of a handler here, not from <see cref="Database"/>.</summary>
        protected TestDatabase StoredData => _storedData;

        public async ValueTask InitializeAsync()
        {
            _database = await TestDatabase.CreateAsync();
            _storedData = _database.OpenReader();
        }

        public async ValueTask DisposeAsync()
        {
            await _storedData.DisposeAsync();
            await _database.DisposeAsync();
        }

        protected static ILogger<T> NoOpLogger<T>() => NullLogger<T>.Instance;

        protected async Task SeedAsync(params object[] entities)
        {
            foreach (var entity in entities)
            {
                Database.Add(entity);
            }

            await Database.SaveChangesAsync(CancellationToken.None);
        }

        /// <summary>Runs once, just before the handler saves: after it read the data and decided what to change.</summary>
        protected void OnNextSave(Action action)
        {
            Database.SavingChanges += Run;

            void Run(object? sender, SavingChangesEventArgs arguments)
            {
                Database.SavingChanges -= Run;
                action();
            }
        }

        /// <summary>Another request stores the entity just before the handler saves.</summary>
        protected void StoreBeforeNextSave(object entity) =>
            OnNextSave(() =>
            {
                StoredData.Add(entity);
                StoredData.SaveChanges();
            });
    }
}
