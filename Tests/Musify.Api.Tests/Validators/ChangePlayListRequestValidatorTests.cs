using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.Validators.PlayLists;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Api.Tests.Validators
{
    public sealed class ChangePlayListRequestValidatorTests
    {
        readonly ChangePlayListRequestValidator _validator = new ChangePlayListRequestValidator();

        [Fact]
        public void Validate_ValidRequest_Passes()
        {
            var result = _validator.Validate(new ChangePlayListRequest("Name", "Description", PlaylistVisibility.Public));

            Assert.True(result.IsValid);
        }

        [Fact]
        public void Validate_NullDescription_Passes()
        {
            var result = _validator.Validate(new ChangePlayListRequest("Name", null, PlaylistVisibility.Private));

            Assert.True(result.IsValid);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_MissingName_Fails(string? name)
        {
            var result = _validator.Validate(new ChangePlayListRequest(name!, null, PlaylistVisibility.Private));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangePlayListRequest.Name));
        }

        [Fact]
        public void Validate_NameOverMaxLength_Fails()
        {
            var result = _validator.Validate(new ChangePlayListRequest(new string('a', 51), null, PlaylistVisibility.Private));

            Assert.False(result.IsValid);
        }

        [Fact]
        public void Validate_DescriptionOverMaxLength_Fails()
        {
            var result = _validator.Validate(new ChangePlayListRequest("Name", new string('a', 257), PlaylistVisibility.Private));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangePlayListRequest.Description));
        }

        [Fact]
        public void Validate_UndefinedVisibility_Fails()
        {
            var result = _validator.Validate(new ChangePlayListRequest("Name", null, (PlaylistVisibility)99));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangePlayListRequest.Visibility));
        }
    }
}
