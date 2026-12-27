using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Persistence;
using Musify.Infrastructure.Tests.TestSupport;
using Npgsql;
using Xunit;

namespace Musify.Infrastructure.Tests.Persistence
{
    [Collection(InfrastructureCollection.Name)]
    public sealed class ContinuousPlayBackQueueMigrationTests(InfrastructureTestFixture fixture)
    {
        const string PreviousMigration = "20261214213251_AddStorageFileCounts";

        const string TestedMigration = "20261223143606_AddContinuousPlayBackQueue";

        const string DatabaseName = "musify_queue_migration_test";

        static readonly Guid _playedEntryId = Guid.NewGuid();

        static readonly Guid _currentEntryId = Guid.NewGuid();

        static readonly Guid _priorityEntryId = Guid.NewGuid();

        static readonly Guid _upcomingEntryId = Guid.NewGuid();

        CancellationToken Token => TestContext.Current.CancellationToken;

        Database CreateDatabase()
        {
            var connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = DatabaseName };

            return new Database(
                new DatabaseConfiguration { ConnectionString = connectionString.ConnectionString },
                new AuditableEntityInterceptor(TimeProvider.System));
        }

        async Task InsertPreviousSessionAsync(Database database)
        {
            await database.Database.ExecuteSqlAsync($"""
                INSERT INTO "PlayBackSessions" ("UserId", "Version", "PositionRevision", "CurrentEntryId", "ContextType",
                    "ContextLibrarySort", "Shuffle", "Repeat", "UpdatedAt", "PositionSeconds", "IsPlaying")
                VALUES (1, 7, 2, {_currentEntryId}, 4, 0, FALSE, 0, now(), 42.5, TRUE)
                """, Token);

            await InsertPreviousEntryAsync(database, _playedEntryId, position: 0, isPriority: false);
            await InsertPreviousEntryAsync(database, _currentEntryId, position: 1, isPriority: false);
            await InsertPreviousEntryAsync(database, _priorityEntryId, position: 2, isPriority: true);
            await InsertPreviousEntryAsync(database, _upcomingEntryId, position: 3, isPriority: false);
        }

        Task InsertPreviousEntryAsync(Database database, Guid entryId, int position, bool isPriority) =>
            database.Database.ExecuteSqlAsync($"""
                INSERT INTO "PlayBackQueueEntries" ("Id", "UserId", "TrackId", "OriginalOrder", "Origin", "IsPriority", "Position")
                VALUES ({entryId}, 1, {Guid.NewGuid()}, {(long)position}, 4, {isPriority}, {position})
                """, Token);

        [Fact]
        public async Task ExistingSession_KeepsItsPlace_AndEntriesReceiveTheirSection()
        {
            await using var database = CreateDatabase();
            await database.Database.EnsureDeletedAsync(Token);
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(PreviousMigration, Token);
            await InsertPreviousSessionAsync(database);

            await migrator.MigrateAsync(TestedMigration, Token);

            var session = await database.PlayBackSessions.SingleAsync(Token);
            Assert.Equal(_currentEntryId, session.CurrentEntryId);
            Assert.Equal(42.5, session.PositionSeconds);
            Assert.True(session.IsAutoplayEnabled);

            var entries = await database.PlayBackQueueEntries.OrderBy(entry => entry.Position).ToListAsync(Token);
            Assert.Equal(
                [_playedEntryId, _currentEntryId, _priorityEntryId, _upcomingEntryId],
                entries.Select(entry => entry.Id));
            Assert.Equal([true, false, false, false], entries.Select(entry => entry.IsPlayed));
            Assert.Equal(
                [
                    PlayBackQueueSection.Context,
                    PlayBackQueueSection.Context,
                    PlayBackQueueSection.Manual,
                    PlayBackQueueSection.Context
                ],
                entries.Select(entry => entry.Section));

            // An instance of the previous version can still add rows without the new columns.
            await InsertPreviousEntryAsync(database, Guid.NewGuid(), position: 4, isPriority: false);

            session.IsAutoplayEnabled = false;
            await database.SaveChangesAsync(Token);
            database.ChangeTracker.Clear();
            Assert.False((await database.PlayBackSessions.SingleAsync(Token)).IsAutoplayEnabled);

            await migrator.MigrateAsync(PreviousMigration, Token);
            await database.Database.EnsureDeletedAsync(Token);
        }

        [Fact]
        public async Task NewSession_CanBeStoredWithAutoplayDisabled()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            await using var database = fixture.CreateDatabase();

            database.PlayBackSessions.Add(new PlayBackSession { UserId = userId, IsAutoplayEnabled = false });
            await database.SaveChangesAsync(Token);
            database.ChangeTracker.Clear();

            Assert.False((await database.PlayBackSessions.SingleAsync(session => session.UserId == userId, Token)).IsAutoplayEnabled);
        }
    }
}
