using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Users;
using Musify.Application.Users.Responses;
using Xunit;

namespace Musify.Application.Tests.Users
{
    public sealed class GetUserByIdQueryHandlerTests : HandlerTestBase
    {
        GetUserByIdQueryHandler CreateHandler() => new GetUserByIdQueryHandler(Database);

        [Fact]
        public async Task Handle_ExistingUser_ReturnsIt()
        {
            var user = TestEntities.User(1, "Jane Doe");
            await SeedAsync(user);

            var result = await CreateHandler().Handle(new GetUserByIdQuery(1), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("Jane Doe", result.AssertSuccess<UserApplicationResponse>().Name);
        }

        [Fact]
        public async Task Handle_UserMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetUserByIdQuery(404), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
