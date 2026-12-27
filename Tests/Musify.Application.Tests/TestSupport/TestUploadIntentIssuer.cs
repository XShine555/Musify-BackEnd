using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Tests.Shared;

namespace Musify.Application.Tests.TestSupport
{
    public static class TestUploadIntentIssuer
    {
        public static UploadIntentIssuer Create(
            IDatabase database,
            IStorageService storageService,
            UploadIntentConfiguration configuration) =>
            new UploadIntentIssuer(
                database,
                new UploadIntentValidator(database, storageService, TestClock.Create()),
                storageService,
                NullLogger<UploadIntentIssuer>.Instance,
                TestConfigurations.Storage(),
                TestConfigurations.Track(),
                TestConfigurations.Album(),
                TestConfigurations.PlayList(),
                configuration,
                TestClock.Create());
    }
}
