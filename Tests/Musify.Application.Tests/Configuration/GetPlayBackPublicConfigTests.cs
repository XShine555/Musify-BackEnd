using Musify.Application.Configuration;
using Musify.Application.Tests.TestSupport;
using Xunit;

namespace Musify.Application.Tests.Configuration
{
    public sealed class GetPlayBackPublicConfigTests
    {
        [Fact]
        public async Task Handle_ReflectsPlayBackConfiguration()
        {
            var playback = TestConfigurations.PlayBack(allowAnonymousListening: true, anonymousFragmentSeconds: 30);
            var handler = new GetPlayBackPublicConfigQueryHandler(playback);

            var response = await handler.Handle(new GetPlayBackPublicConfigQuery(), TestContext.Current.CancellationToken);

            Assert.True(response.AllowAnonymousListening);
            Assert.Equal(30, response.AnonymousFragmentSeconds);
        }

        [Fact]
        public async Task Handle_DefaultsToDisabled()
        {
            var handler = new GetPlayBackPublicConfigQueryHandler(TestConfigurations.PlayBack());

            var response = await handler.Handle(new GetPlayBackPublicConfigQuery(), TestContext.Current.CancellationToken);

            Assert.False(response.AllowAnonymousListening);
        }
    }
}
