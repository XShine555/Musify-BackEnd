using Microsoft.EntityFrameworkCore;
using Musify.Domain.Entities.Users;
using Xunit;

namespace Musify.Application.Tests.TestSupport
{
    public sealed class TestDatabaseTests : HandlerTestBase
    {
        [Fact]
        public async Task SaveChanges_TextLongerThanItsColumn_IsRejectedAsInProduction()
        {
            var tooLong = new string('a', UserFieldLimits.NameMaxLength + 1);
            Database.Users.Add(TestEntities.User(1, tooLong));

            await Assert.ThrowsAsync<DbUpdateException>(() => Database.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task StoredData_UnsavedChange_IsNotVisible()
        {
            var user = TestEntities.User(1, "Stored");
            await SeedAsync(user);

            user.Name = "Unsaved";

            var stored = await StoredData.Users.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Stored", stored.Name);
        }
    }
}
