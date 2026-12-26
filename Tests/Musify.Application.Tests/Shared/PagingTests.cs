using Musify.Application.Shared;
using Xunit;

namespace Musify.Application.Tests.Shared
{
    public sealed class PagingTests
    {
        [Theory]
        [InlineData(1, 1, true)]
        [InlineData(1, 100, true)]
        [InlineData(0, 10, false)]
        [InlineData(-1, 10, false)]
        [InlineData(1, 0, false)]
        [InlineData(1, 101, false)]
        public void Validate_AcceptsOnlyExistingPagesWithinTheMaximumSize(int pageNumber, int pageSize, bool isValid) =>
            Assert.Equal(isValid, Paging.Validate(pageNumber, pageSize) == null);

        [Theory]
        [InlineData(1, true)]
        [InlineData(100, true)]
        [InlineData(0, false)]
        [InlineData(-1, false)]
        [InlineData(101, false)]
        public void ValidateLimit_AcceptsOnlyPositiveLimitsWithinTheMaximumSize(int limit, bool isValid) =>
            Assert.Equal(isValid, Paging.ValidateLimit(limit) == null);
    }
}
