using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Musify.Application.Tests.TestSupport
{
    public abstract class HandlerTestBase : IAsyncLifetime
    {
        TestDatabase _database = null!;

        protected TestDatabase Database => _database;

        public async ValueTask InitializeAsync() => _database = await TestDatabase.CreateAsync();

        public ValueTask DisposeAsync() => _database.DisposeAsync();

        protected static ILogger<T> NoOpLogger<T>() => NullLogger<T>.Instance;

        protected async Task SeedAsync(params object[] entities)
        {
            foreach (var entity in entities)
            {
                Database.Add(entity);
            }

            await Database.SaveChangesAsync(CancellationToken.None);
        }
    }
}
