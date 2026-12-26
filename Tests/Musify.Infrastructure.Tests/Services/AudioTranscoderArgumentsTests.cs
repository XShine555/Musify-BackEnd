using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Services;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    public sealed class AudioTranscoderArgumentsTests
    {
        [Fact]
        public void BuildAudioFileArguments_SourceNameWithQuotes_StaysOneArgument()
        {
            const string sourcePath = "/work/source.mp3\" -f null \"x";
            var configuration = new FfmpegConfiguration { AdditionalArguments = " -threads  2 " };

            var arguments = AudioTranscoderService.BuildAudioFileArguments(
                sourcePath,
                "/work",
                configuration,
                AudioRenditionPlanner.Plan(128, configuration));

            Assert.Equal(sourcePath, arguments[arguments.ToList().IndexOf("-i") + 1]);
            Assert.DoesNotContain("-f", arguments);
            Assert.Equal("2", arguments[arguments.ToList().IndexOf("-threads") + 1]);
            Assert.Equal(Path.Combine("/work", configuration.OutputFileName), arguments.Single(argument => argument.EndsWith(configuration.OutputFileName, StringComparison.Ordinal)));
        }
    }
}
