using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Musify.Domain.Entities.Users;
using Musify.Infrastructure.Tests.TestSupport;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Infrastructure.Tests.Persistence
{
    [Collection(InfrastructureCollection.Name)]
    public sealed class AuditableEntityInterceptorTests(InfrastructureTestFixture fixture)
    {
        readonly FakeTimeProvider _clock = TestClock.Create();

        static User CreateUser(string name) =>
            new User { Id = Random.Shared.NextInt64(1, long.MaxValue), Name = name, NormalizedName = name.ToUpperInvariant() };

        async Task<User> ReadStoredAsync(long userId)
        {
            await using var reader = fixture.CreateDatabase();
            return await reader.Users.SingleAsync(user => user.Id == userId, TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task SavingChanges_NewEntity_SetsCreatedAtAndUpdatedAtToNow()
        {
            await using var database = fixture.CreateDatabase(_clock);
            var user = CreateUser("audit-user");
            database.Users.Add(user);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var stored = await ReadStoredAsync(user.Id);
            Assert.Equal(TestClock.Now, stored.CreatedAt);
            Assert.Equal(TestClock.Now, stored.UpdatedAt);
        }

        [Fact]
        public async Task SavingChanges_ModifiedEntity_BumpsUpdatedAtButKeepsCreatedAt()
        {
            await using var database = fixture.CreateDatabase(_clock);
            var user = CreateUser("audit-user-2");
            database.Users.Add(user);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            _clock.Advance(TimeSpan.FromMinutes(1));
            user.Name = "audit-user-2-renamed";
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var stored = await ReadStoredAsync(user.Id);
            Assert.Equal(TestClock.Now, stored.CreatedAt);
            Assert.Equal(TestClock.Now.AddMinutes(1), stored.UpdatedAt);
        }
    }
}
