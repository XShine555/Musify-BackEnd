using Musify.Application.Mixes;
using Musify.Application.Mixes.Responses;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Mixes
{
    public sealed class GetMixesByUserIdQueryHandlerTests : HandlerTestBase
    {
        GetMixesByUserIdQueryHandler CreateHandler() => new GetMixesByUserIdQueryHandler(Database);

        [Fact]
        public async Task Handle_ReturnsOnlyThatUsersMixesOrderedByPosition()
        {
            var owner = TestEntities.User(1, "owner");
            var other = TestEntities.User(2, "other");
            var second = TestEntities.Mix(owner.Id, "Second", position: 1);
            var first = TestEntities.Mix(owner.Id, "First", position: 0);
            var theirs = TestEntities.Mix(other.Id, "Theirs");
            await SeedAsync(owner, other, second, first, theirs);

            var result = await CreateHandler().Handle(new GetMixesByUserIdQuery(owner.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(["First", "Second"], result.AssertSuccess<IReadOnlyList<MixApplicationResponse>>().Select(mix => mix.Title));
        }

        [Fact]
        public async Task Handle_MixWithMoreTracksThanTheCover_ReturnsTheFirstFourAndCountsOnlyTheActiveOnes()
        {
            var owner = TestEntities.User();
            var mix = TestEntities.Mix(owner.Id);
            var tracks = Enumerable.Range(0, 7)
                .Select(position => TestEntities.Track(owner, $"Track {position}"))
                .ToList();
            tracks[1].LifeCycleStatus = LifeCycleStatus.Removing;
            var items = tracks.Select((track, position) => TestEntities.MixItem(mix.Id, track.Id, position)).Reverse();
            var listen = TestEntities.ListeningHistory(owner.Id, tracks[0].Id);
            await SeedAsync([owner, mix, listen, .. tracks, .. items]);

            var result = await CreateHandler().Handle(new GetMixesByUserIdQuery(owner.Id), TestContext.Current.CancellationToken);

            var response = Assert.Single(result.AssertSuccess<IReadOnlyList<MixApplicationResponse>>());
            Assert.Equal(6, response.ItemCount);
            Assert.Equal(["Track 0", "Track 2", "Track 3", "Track 4"], response.Items.Select(item => item.Title));
            Assert.Equal([1, 0, 0, 0], response.Items.Select(item => item.ListensCount));
            Assert.All(response.Items, item => Assert.Equal(owner.Name, item.Artist));
        }

        [Fact]
        public async Task Handle_NoMixes_ReturnsEmptyList()
        {
            var owner = TestEntities.User();
            await SeedAsync(owner);

            var result = await CreateHandler().Handle(new GetMixesByUserIdQuery(owner.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Empty(result.AssertSuccess<IReadOnlyList<MixApplicationResponse>>());
        }
    }
}
