using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Persistence;
using Musify.Infrastructure.Tests.TestSupport;
using Npgsql;
using Xunit;

namespace Musify.Infrastructure.Tests.Persistence
{
    [Collection(InfrastructureCollection.Name)]
    public sealed class DataMigrationTests(InfrastructureTestFixture fixture) : IAsyncLifetime
    {
        const string OriginalFileKeysMigration = "20261224231853_AddOriginalFileKeys";

        const string UniqueUserTrackMigration = "20261224231859_AddUniqueUserTrack";

        const string FailedPictureMigration = "20261224231903_KeepResourcesWithoutTheirFailedPicture";

        const string DropUploadMigration = "20261225145129_DropUpload";

        const string IndexListeningHistoryMigration = "20261225145558_IndexListeningHistory";

        const string DailyJobRunsMigration = "20261225150548_AddDailyJobRuns";

        const string DatabaseName = "musify_data_migration_test";

        Database _database = null!;

        CancellationToken Token => TestContext.Current.CancellationToken;

        public async ValueTask InitializeAsync()
        {
            var connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = DatabaseName };
            _database = new Database(
                new DatabaseConfiguration { ConnectionString = connectionString.ConnectionString },
                new AuditableEntityInterceptor(TimeProvider.System));
            await _database.Database.EnsureDeletedAsync(Token);
        }

        public async ValueTask DisposeAsync()
        {
            await _database.Database.EnsureDeletedAsync(CancellationToken.None);
            await _database.DisposeAsync();
        }

        Task MigrateAsync(string? targetMigration) =>
            _database.GetService<IMigrator>().MigrateAsync(targetMigration, Token);

        Task InsertUserTrackAsync(long userId, Guid trackId) =>
            _database.Database.ExecuteSqlAsync($"""
                INSERT INTO "UserHasTrack" ("Id", "UserId", "TrackId") VALUES ({Guid.NewGuid()}, {userId}, {trackId})
                """, Token);

        [Fact]
        public async Task RepeatedLibraryEntries_AreReducedToOne_AndCannotBeAddedAgain()
        {
            await MigrateAsync(OriginalFileKeysMigration);

            // The entries are the subject of this test: skip the rows they point to.
            await _database.Database.OpenConnectionAsync(Token);
            await _database.Database.ExecuteSqlAsync($"SET session_replication_role = replica", Token);
            var repeatedTrackId = Guid.NewGuid();
            var trackId = Guid.NewGuid();
            await InsertUserTrackAsync(1, repeatedTrackId);
            await InsertUserTrackAsync(1, repeatedTrackId);
            await InsertUserTrackAsync(1, repeatedTrackId);
            await InsertUserTrackAsync(1, trackId);
            await InsertUserTrackAsync(2, repeatedTrackId);

            await MigrateAsync(targetMigration: null);

            var entries = await _database.UserHasTracks.AsNoTracking().ToListAsync(Token);
            Assert.Equal(3, entries.Count);
            Assert.Equal(
                new[] { repeatedTrackId, trackId }.Order(),
                entries.Where(entry => entry.UserId == 1).Select(entry => entry.TrackId).Order());

            var exception = await Assert.ThrowsAsync<PostgresException>(() => InsertUserTrackAsync(2, repeatedTrackId));
            Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);

            await MigrateAsync(OriginalFileKeysMigration);
            await InsertUserTrackAsync(2, repeatedTrackId);
        }

        [Fact]
        public async Task ResourcesWithAFailedPicture_BecomeActive_AndOnlyLoseThePictureThatWasNeverProcessed()
        {
            await MigrateAsync(UniqueUserTrackMigration);
            var user = TestEntities.User();
            var unprocessedAlbum = CreateFailedAlbum(user.Id, smallName: "cover.webp");
            var processedAlbum = CreateFailedAlbum(user.Id, smallName: "small.webp");
            var unprocessedPlayList = CreateFailedPlayList(user.Id, smallName: "cover.webp");
            var processedPlayList = CreateFailedPlayList(user.Id, smallName: "small.webp");
            var removingPlayList = TestEntities.PlayList(user.Id, lifeCycleStatus: LifeCycleStatus.Removing);
            _database.AddRange(
                user, unprocessedAlbum, processedAlbum, unprocessedPlayList, processedPlayList, removingPlayList);
            await _database.SaveChangesAsync(Token);
            _database.ChangeTracker.Clear();

            await MigrateAsync(targetMigration: null);

            var albums = await _database.Albums.AsNoTracking().ToDictionaryAsync(album => album.Id, Token);
            Assert.All(albums.Values, album => Assert.Equal(LifeCycleStatus.Active, album.LifeCycleStatus));
            Assert.Null(albums[unprocessedAlbum.Id].Pictures);
            Assert.Equal("small.webp", albums[processedAlbum.Id].Pictures?.SmallName);

            var playLists = await _database.PlayLists.AsNoTracking().ToDictionaryAsync(playList => playList.Id, Token);
            Assert.Equal(LifeCycleStatus.Active, playLists[unprocessedPlayList.Id].LifeCycleStatus);
            Assert.Null(playLists[unprocessedPlayList.Id].Pictures);
            Assert.Equal(LifeCycleStatus.Active, playLists[processedPlayList.Id].LifeCycleStatus);
            Assert.Equal("small.webp", playLists[processedPlayList.Id].Pictures?.SmallName);
            Assert.Equal(LifeCycleStatus.Removing, playLists[removingPlayList.Id].LifeCycleStatus);
        }

        [Fact]
        public async Task RemovedPriorityFlag_IsRestoredFromTheSectionWhenTheMigrationIsReverted()
        {
            await MigrateAsync(targetMigration: null);
            var manualEntry = CreateQueueEntry(PlayBackQueueSection.Manual);
            var contextEntry = CreateQueueEntry(PlayBackQueueSection.Context);
            _database.AddRange(new PlayBackSession { UserId = 1 }, manualEntry, contextEntry);
            await _database.SaveChangesAsync(Token);

            await MigrateAsync(DropUploadMigration);

            var priorityEntryIds = await _database.Database
                .SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM "PlayBackQueueEntries" WHERE "IsPriority" """)
                .ToListAsync(Token);
            Assert.Equal([manualEntry.Id], priorityEntryIds);
        }

        [Fact]
        public async Task ExistingMixes_KeepTheirItemsAndReceiveTheirKind()
        {
            await MigrateAsync(IndexListeningHistoryMigration);
            var user = TestEntities.User();
            var track = TestEntities.Track(user);
            _database.AddRange(user, track);
            await _database.SaveChangesAsync(Token);
            var discoveryId = await InsertMixAsync(user.Id, track.Id, "Descubrimiento", position: 0);
            var dailyId = await InsertMixAsync(user.Id, track.Id, "Tu mezcla diaria", position: 1);
            var onlyDailyId = await InsertMixAsync(user.Id, track.Id, "Tu mezcla diaria", position: 0);
            var renamedFirstId = await InsertMixAsync(user.Id, track.Id, "Another title", position: 0);
            var renamedSecondId = await InsertMixAsync(user.Id, track.Id, "Another title", position: 1);

            await MigrateAsync(targetMigration: null);

            var kinds = await _database.Mixes.AsNoTracking().ToDictionaryAsync(mix => mix.Id, mix => mix.Kind, Token);
            Assert.Equal(5, kinds.Count);
            Assert.Equal(MixKind.Discovery, kinds[discoveryId]);
            Assert.Equal(MixKind.Daily, kinds[dailyId]);
            Assert.Equal(MixKind.Daily, kinds[onlyDailyId]);
            Assert.Equal(MixKind.Discovery, kinds[renamedFirstId]);
            Assert.Equal(MixKind.Daily, kinds[renamedSecondId]);
            Assert.Equal(5, await _database.MixItems.CountAsync(Token));

            await MigrateAsync(IndexListeningHistoryMigration);
            Assert.Equal(5, await _database.MixItems.CountAsync(Token));
        }

        async Task<Guid> InsertMixAsync(long userId, Guid trackId, string title, int position)
        {
            var mixId = Guid.NewGuid();
            await _database.Database.ExecuteSqlAsync($"""
                INSERT INTO "Mixes" ("Id", "UserId", "Title", "Position", "CreatedAt", "UpdatedAt")
                VALUES ({mixId}, {userId}, {title}, {position}, now(), now());
                INSERT INTO "MixItems" ("Id", "MixId", "Position", "TrackId")
                VALUES ({Guid.NewGuid()}, {mixId}, 0, {trackId});
                """, Token);

            return mixId;
        }

        [Fact]
        public async Task HangfireObjects_AreRemovedAndNothingElseInItsSchema()
        {
            await MigrateAsync(DailyJobRunsMigration);
            await _database.Database.ExecuteSqlAsync($"""
                CREATE SCHEMA hangfire;
                CREATE TABLE hangfire.job (id bigint PRIMARY KEY);
                CREATE TABLE hangfire.state (id bigint PRIMARY KEY, jobid bigint NOT NULL REFERENCES hangfire.job (id));
                CREATE TABLE hangfire.set (id bigint PRIMARY KEY);
                CREATE TABLE hangfire.other (id bigint PRIMARY KEY);
                INSERT INTO hangfire.job VALUES (1);
                INSERT INTO hangfire.state VALUES (1, 1);
                """, Token);

            await MigrateAsync(targetMigration: null);

            Assert.Equal(["other"], await GetHangfireTablesAsync());

            await MigrateAsync(DailyJobRunsMigration);
            await _database.Database.ExecuteSqlAsync($"DROP TABLE hangfire.other", Token);
            await MigrateAsync(targetMigration: null);

            Assert.Equal(0, await CountAsync($"""SELECT count(*)::int AS "Value" FROM pg_namespace WHERE nspname = 'hangfire'"""));
        }

        Task<List<string>> GetHangfireTablesAsync() => _database.Database
            .SqlQuery<string>($"""SELECT table_name::text AS "Value" FROM information_schema.tables WHERE table_schema = 'hangfire'""")
            .ToListAsync(Token);

        Task<int> CountAsync(FormattableString query) => _database.Database.SqlQuery<int>(query).SingleAsync(Token);

        [Fact]
        public async Task LatestMigrations_RevertedAndAppliedAgain_KeepTheRows()
        {
            await MigrateAsync(targetMigration: null);
            var user = TestEntities.User();
            var track = TestEntities.Track(user);
            var mix = TestEntities.Mix(user.Id, "Tu mezcla diaria", kind: MixKind.Daily);
            _database.AddRange(
                user, track, mix,
                TestEntities.MixItem(mix.Id, track.Id),
                TestEntities.ListeningHistory(user.Id, track.Id),
                TestEntities.ListeningHistory(user.Id, track.Id, isCounted: false),
                new PlayBackSession { UserId = user.Id },
                CreateQueueEntry(PlayBackQueueSection.Manual));
            await _database.SaveChangesAsync(Token);
            _database.ChangeTracker.Clear();

            await MigrateAsync(FailedPictureMigration);

            Assert.Equal(1, await CountAsync($"""SELECT count(*)::int AS "Value" FROM "Tracks" WHERE NOT "DownloadRequested" AND "RetryCount" = 0"""));
            Assert.Equal(1, await CountAsync($"""SELECT count(*)::int AS "Value" FROM "PlayBackSessions" WHERE "IsAutoplayEnabled" """));
            await _database.Database.ExecuteSqlAsync($"""
                INSERT INTO "Upload" ("Id", "Bucket", "Key", "ContentType", "CreatedTime", "State")
                VALUES ({Guid.NewGuid()}, 'bucket', 'key', 'image/webp', now(), 2)
                """, Token);

            await MigrateAsync(targetMigration: null);

            Assert.Equal(track.Title, (await _database.Tracks.AsNoTracking().SingleAsync(Token)).Title);
            Assert.Equal(MixKind.Daily, (await _database.Mixes.AsNoTracking().SingleAsync(Token)).Kind);
            Assert.Equal(1, await _database.MixItems.CountAsync(Token));
            Assert.Equal(2, await _database.ListeningHistories.CountAsync(Token));
            Assert.Equal(user.Id, (await _database.PlayBackSessions.AsNoTracking().SingleAsync(Token)).UserId);
            Assert.Equal(PlayBackQueueSection.Manual, (await _database.PlayBackQueueEntries.AsNoTracking().SingleAsync(Token)).Section);
        }

        [Fact]
        public void Model_HasNoChangeWithoutAMigration()
        {
            Assert.False(_database.Database.HasPendingModelChanges());
        }

        static PlayBackQueueEntry CreateQueueEntry(PlayBackQueueSection section) => new PlayBackQueueEntry
        {
            Id = Guid.NewGuid(),
            UserId = 1,
            TrackId = Guid.NewGuid(),
            Origin = PlayBackEntryOrigin.Library,
            Section = section
        };

        static Album CreateFailedAlbum(long userId, string smallName)
        {
            var album = TestEntities.Album(userId, pictures: new CoverPictures
            {
                OriginalName = "cover.webp",
                SmallName = smallName,
                MediumName = smallName,
                LargeName = smallName
            });
            album.LifeCycleStatus = LifeCycleStatus.Failed;

            return album;
        }

        static PlayList CreateFailedPlayList(long userId, string smallName) => TestEntities.PlayList(
            userId,
            pictures: new CoverPictures
            {
                OriginalName = "cover.webp",
                SmallName = smallName,
                MediumName = smallName,
                LargeName = smallName
            },
            lifeCycleStatus: LifeCycleStatus.Failed);
    }
}
