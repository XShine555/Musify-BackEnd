using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Musify.Application.Configuration;
using Xunit;

namespace Musify.Application.Tests.Configuration
{
    public sealed class ValidatedOptionsTests
    {
        static UploadIntentConfiguration Bind(string key, string value)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { [$"UploadIntent:{key}"] = value })
                .Build();
            var services = new ServiceCollection();
            services.AddValidatedOptions<UploadIntentConfiguration>(configuration, UploadIntentConfiguration.SectionName);
            using var provider = services.BuildServiceProvider();

            return provider.GetRequiredService<UploadIntentConfiguration>();
        }

        [Fact]
        public void KnownKey_IsRead()
        {
            Assert.Equal(9, Bind("TemporalUploadsRetentionDays", "9").TemporalUploadsRetentionDays);
        }

        [Fact]
        public void UnknownKey_IsRejectedInsteadOfIgnored()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => Bind("TempUploadsRetentionDays", "9"));

            Assert.Contains("TempUploadsRetentionDays", exception.Message);
        }
    }
}
