using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Services;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackEnumValidationTests
    {
        [Fact]
        public async Task Snapshot_MapsNoneToNoContext()
        {
            await using var database = await TestDatabase.CreateAsync();
            database.PlayBackSessions.Add(new PlayBackSession { UserId = 1, ContextType = PlayBackContextKind.None });
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var snapshot = await CreateReader(database).GetAsync(1, TestContext.Current.CancellationToken);

            Assert.Null(snapshot.State.Context);
        }

        [Fact]
        public async Task Snapshot_RejectsInvalidStoredContextThroughItsDispatchFallback()
        {
            await using var database = await TestDatabase.CreateAsync();
            database.PlayBackSessions.Add(new PlayBackSession { UserId = 1, ContextType = (PlayBackContextKind)99 });
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            await Assert.ThrowsAsync<InvalidOperationException>(() => CreateReader(database)
                .GetAsync(1, TestContext.Current.CancellationToken));
        }

        [Theory]
        [InlineData(PlayBackLibrarySort.None, PlayBackLibrarySort.Title)]
        [InlineData(PlayBackLibrarySort.Title, PlayBackLibrarySort.Title)]
        [InlineData(PlayBackLibrarySort.Newest, PlayBackLibrarySort.Newest)]
        public async Task Snapshot_UsesStoredLibrarySortOrDefaultsToTitle(
            PlayBackLibrarySort storedSort,
            PlayBackLibrarySort expectedSort)
        {
            await using var database = await TestDatabase.CreateAsync();
            database.PlayBackSessions.Add(new PlayBackSession
            {
                UserId = 1,
                ContextType = PlayBackContextKind.Library,
                ContextLibrarySort = storedSort
            });
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var snapshot = await CreateReader(database).GetAsync(1, TestContext.Current.CancellationToken);

            var context = Assert.IsType<LibraryPlayBackContext>(snapshot.State.Context);
            Assert.Equal(expectedSort, context.Sort);
        }

        [Fact]
        public async Task Snapshot_DoesNotValidateUnusedSortMetadataOnAnotherContext()
        {
            await using var database = await TestDatabase.CreateAsync();
            database.PlayBackSessions.Add(new PlayBackSession
            {
                UserId = 1,
                ContextType = PlayBackContextKind.Favorites,
                ContextLibrarySort = (PlayBackLibrarySort)99
            });
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var snapshot = await CreateReader(database).GetAsync(1, TestContext.Current.CancellationToken);

            Assert.IsType<FavoritesPlayBackContext>(snapshot.State.Context);
        }

        static PlayBackSnapShotReader CreateReader(TestDatabase database)
        {
            return new PlayBackSnapShotReader(database, new PlayBackStateStore(database));
        }
    }
}
