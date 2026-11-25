using Musify.Api.Mappers;
using Musify.Application.Shared;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Api.Tests.Mappers
{
    public sealed class CoAuthorResponseMapperTests
    {
        const long LargeUserId = 9_007_199_254_740_993;

        [Fact]
        public void ToResponse_CoAuthor_MapsTheUserIdToADecimalString()
        {
            var response = CoAuthorResponseMapper.ToResponse(new CoAuthorApplicationResponse(LargeUserId, "name"));

            Assert.Equal("9007199254740993", response.UserId);
            Assert.Equal("name", response.Name);
        }

        [Fact]
        public void ToResponse_Member_MapsBothUserIdsToDecimalStringsAndKeepsTheStatus()
        {
            var value = new CoAuthorMemberApplicationResponse(
                LargeUserId, "name", CoAuthorStatus.Pending, LargeUserId - 1, TestClock.Now, null);

            var response = CoAuthorResponseMapper.ToResponse(value);

            Assert.Equal("9007199254740993", response.UserId);
            Assert.Equal("9007199254740992", response.InvitedByUserId);
            Assert.Equal(CoAuthorStatus.Pending, response.Status);
            Assert.Null(response.AcceptedAt);
        }

        [Fact]
        public void ToResponse_Members_KeepTheOrder()
        {
            var first = new CoAuthorMemberApplicationResponse(1, "first", CoAuthorStatus.Accepted, 9, TestClock.Now, TestClock.Now);
            var second = new CoAuthorMemberApplicationResponse(2, "second", CoAuthorStatus.Pending, 9, TestClock.Now, null);

            var response = CoAuthorResponseMapper.ToResponse(new CoAuthorMembersApplicationResponse([first, second]));

            Assert.Equal(["first", "second"], response.Items.Select(item => item.Name));
        }
    }
}
