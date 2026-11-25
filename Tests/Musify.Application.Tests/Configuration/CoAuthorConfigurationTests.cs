using System.ComponentModel.DataAnnotations;
using Musify.Application.Configuration;
using Xunit;

namespace Musify.Application.Tests.Configuration
{
    public sealed class CoAuthorConfigurationTests
    {
        static bool IsValid(CoAuthorConfiguration configuration) =>
            Validator.TryValidateObject(configuration, new ValidationContext(configuration), [], validateAllProperties: true);

        [Fact]
        public void Defaults_AllowTenCoAuthorsAndAreValid()
        {
            var configuration = new CoAuthorConfiguration();

            Assert.Equal(10, configuration.MaximumPerResource);
            Assert.True(IsValid(configuration));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(101)]
        public void MaximumPerResource_OutsideTheAllowedRange_IsInvalid(int maximum)
        {
            Assert.False(IsValid(new CoAuthorConfiguration { MaximumPerResource = maximum }));
        }
    }
}
