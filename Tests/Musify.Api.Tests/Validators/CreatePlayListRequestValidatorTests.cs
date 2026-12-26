using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.Validators.PlayLists;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Api.Tests.Validators
{
    public sealed class CreatePlayListRequestValidatorTests
    {
        static bool IsValid(int nameLength, int? descriptionLength) =>
            new CreatePlayListRequestValidator()
                .Validate(new CreatePlayListRequest(
                    new string('a', nameLength),
                    descriptionLength.HasValue ? new string('b', descriptionLength.Value) : null,
                    null,
                    PlaylistVisibility.Private))
                .IsValid;

        [Theory]
        [InlineData(0, null, false)]
        [InlineData(1, null, true)]
        [InlineData(50, 256, true)]
        [InlineData(51, null, false)]
        [InlineData(1, 257, false)]
        public void Validate_NameAndDescriptionLength_AreLimited(int nameLength, int? descriptionLength, bool isValid) =>
            Assert.Equal(isValid, IsValid(nameLength, descriptionLength));
    }
}
