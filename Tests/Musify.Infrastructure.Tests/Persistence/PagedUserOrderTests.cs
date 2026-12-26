using Musify.Application.Shared;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Users;
using Musify.Application.Users.Responses;
using Musify.Infrastructure.Tests.TestSupport;
using Xunit;

namespace Musify.Infrastructure.Tests.Persistence
{
    /// <summary>PostgreSQL returns equal rows in the order they were saved, unlike the test database in memory.</summary>
    [Collection(InfrastructureCollection.Name)]
    public sealed class PagedUserOrderTests(InfrastructureTestFixture fixture)
    {
        [Fact]
        public async Task UsersWithTheSameName_AreOrderedByIdAcrossPages()
        {
            var token = TestContext.Current.CancellationToken;
            var name = $"same-{Guid.NewGuid():N}";
            var firstId = DateTime.UtcNow.Ticks;
            long[] ids = [firstId, firstId + 1, firstId + 2];
            await using var database = fixture.CreateDatabase();
            foreach (var id in ids.Reverse())
            {
                database.Users.Add(TestEntities.User(id, name));
                await database.SaveChangesAsync(token);
            }

            var handler = new GetUsersQueryHandler(database);
            var returnedIds = new List<long>();
            for (var pageNumber = 1; pageNumber <= ids.Length; pageNumber++)
            {
                var result = await handler.Handle(new GetUsersQuery(pageNumber, 1, name, null), token);
                var page = Assert.IsType<PaginatedResponse<UserSummaryResponse>>(result.Value);
                returnedIds.Add(Assert.Single(page.Items).Id);
            }

            Assert.Equal(ids, returnedIds);
        }
    }
}
