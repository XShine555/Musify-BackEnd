using Musify.Api.DataTransferObjects.CoAuthors;
using Musify.Api.Validators.CoAuthors;
using Xunit;

namespace Musify.Api.Tests.Validators
{
    public sealed class InviteCoAuthorRequestValidatorTests
    {
        readonly InviteCoAuthorRequestValidator _validator = new InviteCoAuthorRequestValidator();

        [Fact]
        public void Validate_PositiveUserId_IsValid()
        {
            Assert.True(_validator.Validate(new InviteCoAuthorRequest(42)).IsValid);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Validate_NonPositiveUserId_IsInvalid(long userId)
        {
            Assert.False(_validator.Validate(new InviteCoAuthorRequest(userId)).IsValid);
        }
    }
}
