using Microsoft.EntityFrameworkCore;
using Musify.Application.Mixes;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Listening;
using Musify.Domain.Entities.Mixes;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Mixes
{
    public sealed class GenerateMixesForUserCommandHandlerTests : HandlerTestBase
    {
        GenerateMixesForUserCommandHandler CreateHandler() => new GenerateMixesForUserCommandHandler(
            Database, TestConfigurations.Mix(), NoOpLogger<GenerateMixesForUserCommandHandler>());

        [Fact]
        public async Task Handle_NoTracks_DoesNotCreateAnyMix()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var result = await CreateHandler().Handle(new GenerateMixesForUserCommand(user.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Empty(await Database.Mixes.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_AllTracksAlreadyListenedTo_CreatesOnlyTheDailyMix()
        {
            var user = TestEntities.User();
            var track = TestEntities.Track(user);
            await SeedAsync(
                user, track,
                new UserHasTrack { UserId = user.Id, TrackId = track.Id },
                TestEntities.ListeningHistory(user.Id, track.Id));

            var result = await CreateHandler().Handle(new GenerateMixesForUserCommand(user.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var mixes = await Database.Mixes.ToListAsync(TestContext.Current.CancellationToken);
            Assert.Single(mixes);
            Assert.Equal(MixKind.Daily, mixes[0].Kind);
            Assert.Equal("Tu mezcla diaria", mixes[0].Title);
        }

        [Fact]
        public async Task Handle_UnheardTracksInLibrary_CreatesDiscoveryAndDailyMixes_AndReplacesPreviousMixes()
        {
            var user = TestEntities.User();
            var listenedTrack = TestEntities.Track(user, "Listened Track");
            var unheardTrack = TestEntities.Track(user, "Unheard Track");

            var staleMix = TestEntities.Mix(user.Id, "Stale Mix");
            var staleItem = TestEntities.MixItem(staleMix.Id, listenedTrack.Id);

            await SeedAsync(
                user, listenedTrack, unheardTrack, staleMix, staleItem,
                new UserHasTrack { UserId = user.Id, TrackId = listenedTrack.Id },
                new UserHasTrack { UserId = user.Id, TrackId = unheardTrack.Id },
                TestEntities.ListeningHistory(user.Id, listenedTrack.Id));

            var result = await CreateHandler().Handle(new GenerateMixesForUserCommand(user.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var mixes = await Database.Mixes.ToListAsync(TestContext.Current.CancellationToken);
            Assert.DoesNotContain(mixes, mix => mix.Title == "Stale Mix");
            Assert.Contains(mixes, mix => mix.Kind == MixKind.Discovery && mix.Title == "Descubrimiento");
            Assert.Contains(mixes, mix => mix.Kind == MixKind.Daily && mix.Title == "Tu mezcla diaria");
            Assert.Empty(await Database.MixItems.Where(item => item.MixId == staleMix.Id).ToListAsync(TestContext.Current.CancellationToken));

            var discoveryMix = mixes.Single(mix => mix.Title == "Descubrimiento");
            var discoveryItems = await Database.MixItems
                .Where(item => item.MixId == discoveryMix.Id)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.All(discoveryItems, item => Assert.Equal(unheardTrack.Id, item.TrackId));
        }

        [Fact]
        public async Task Handle_TrackWithOnlyUncountedListens_IsTreatedAsUnheard()
        {
            var user = TestEntities.User();
            var skipped = TestEntities.Track(user, "Only skipped");
            await SeedAsync(
                user, skipped,
                new UserHasTrack { UserId = user.Id, TrackId = skipped.Id },
                TestEntities.ListeningHistory(user.Id, skipped.Id, playedSeconds: 3, isCounted: false));

            await CreateHandler().Handle(new GenerateMixesForUserCommand(user.Id), TestContext.Current.CancellationToken);

            var mixes = await Database.Mixes.ToListAsync(TestContext.Current.CancellationToken);
            Assert.Contains(mixes, mix => mix.Title == "Descubrimiento");
        }
    }
}
