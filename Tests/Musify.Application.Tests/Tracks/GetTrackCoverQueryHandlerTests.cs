using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class GetTrackCoverQueryHandlerTests : HandlerTestBase
    {
        GetTrackCoverQueryHandler CreateHandler() =>
            new(Database, new CoverLocator(TestConfigurations.Storage("covers-bucket")), TestConfigurations.Track());

        [Theory]
        [InlineData(PictureSize.Small, "small.webp")]
        [InlineData(PictureSize.Medium, "medium.webp")]
        [InlineData(PictureSize.Large, "large.webp")]
        public async Task Handle_ProcessedTrack_ReturnsRequestedSize(PictureSize size, string expectedFileName)
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(new GetTrackCoverQuery(track.Id, size), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("covers-bucket", result.AssertSuccess<CoverLocation>().Bucket);
            Assert.EndsWith(expectedFileName, result.AssertSuccess<CoverLocation>().Key);
            Assert.Equal("image/webp", result.AssertSuccess<CoverLocation>().ContentType);
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetTrackCoverQuery(Guid.NewGuid(), PictureSize.Small), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_UndefinedSize_ReturnsValidationError()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(new GetTrackCoverQuery(track.Id, (PictureSize)99), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task Handle_PictureNotProcessedYet_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, pictures: TestEntities.PendingPictures());
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(new GetTrackCoverQuery(track.Id, PictureSize.Small), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
