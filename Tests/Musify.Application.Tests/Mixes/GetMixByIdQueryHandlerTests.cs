using Musify.Application.Mixes;
using Musify.Application.Mixes.Responses;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Mixes
{
    public sealed class GetMixByIdQueryHandlerTests : HandlerTestBase
    {
        GetMixByIdQueryHandler CreateHandler() => new GetMixByIdQueryHandler(Database);

        [Fact]
        public async Task Handle_OwnedMix_ReturnsItWithOrderedItems()
        {
            var owner = TestEntities.User();
            var firstTrack = TestEntities.Track(owner, "First");
            var secondTrack = TestEntities.Track(owner, "Second");
            var mix = TestEntities.Mix(owner.Id, "Discovery", kind: MixKind.Daily);
            var second = TestEntities.MixItem(mix.Id, secondTrack.Id, position: 1);
            var first = TestEntities.MixItem(mix.Id, firstTrack.Id, position: 0);
            await SeedAsync(owner, firstTrack, secondTrack, mix, second, first);

            var result = await CreateHandler().Handle(new GetMixByIdQuery(owner.Id, mix.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("Discovery", result.AssertSuccess<MixApplicationResponse>().Title);
            Assert.Equal(MixKind.Daily, result.AssertSuccess<MixApplicationResponse>().Kind);
            Assert.Equal(["First", "Second"], result.AssertSuccess<MixApplicationResponse>().Items.Select(item => item.Title));
        }

        [Fact]
        public async Task Handle_MixMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetMixByIdQuery(1, Guid.NewGuid()), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_MixBelongsToAnotherUser_ReturnsNotFound()
        {
            var owner = TestEntities.User(1, "owner");
            var mix = TestEntities.Mix(owner.Id);
            await SeedAsync(owner, mix);

            var result = await CreateHandler().Handle(new GetMixByIdQuery(2, mix.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
