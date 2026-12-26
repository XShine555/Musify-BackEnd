using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Persistence;
using Musify.Infrastructure.Tests.TestSupport;
using Npgsql;
using Xunit;

namespace Musify.Infrastructure.Tests.Persistence
{
    [Collection(InfrastructureCollection.Name)]
    public sealed class UniquePlayListTrackMigrationTests(InfrastructureTestFixture fixture)
    {
        const string PreviousMigration = "20261224121243_AddFeaturedPlayList";

        const string DatabaseName = "musify_unique_playlist_track_test";

        CancellationToken Token => TestContext.Current.CancellationToken;

        Database CreateDatabase()
        {
            var connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = DatabaseName };

            return new Database(
                new DatabaseConfiguration { ConnectionString = connectionString.ConnectionString },
                new AuditableEntityInterceptor(TimeProvider.System));
        }

        Task InsertLinkAsync(Database database, Guid playListId, Guid trackId, int position) =>
            database.Database.ExecuteSqlAsync($"""
                INSERT INTO "PlayListHasTrack" ("Id", "PlayListId", "TrackId", "Position", "AddedAt")
                VALUES ({Guid.NewGuid()}, {playListId}, {trackId}, {position}, now())
                """, Token);

        [Fact]
        public async Task DuplicatedTracks_KeepTheirFirstPosition_AndCannotBeAddedAgain()
        {
            await using var database = CreateDatabase();
            await database.Database.EnsureDeletedAsync(Token);
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(PreviousMigration, Token);

            // The links are the subject of this test: skip the rows they point to.
            await database.Database.OpenConnectionAsync(Token);
            await database.Database.ExecuteSqlAsync($"SET session_replication_role = replica", Token);
            var playListId = Guid.NewGuid();
            var otherPlayListId = Guid.NewGuid();
            var duplicatedTrackId = Guid.NewGuid();
            var trackId = Guid.NewGuid();
            await InsertLinkAsync(database, playListId, duplicatedTrackId, position: 0);
            await InsertLinkAsync(database, playListId, trackId, position: 1);
            await InsertLinkAsync(database, playListId, duplicatedTrackId, position: 2);
            await InsertLinkAsync(database, playListId, duplicatedTrackId, position: 2);
            await InsertLinkAsync(database, otherPlayListId, duplicatedTrackId, position: 0);

            await migrator.MigrateAsync(targetMigration: null, Token);

            var links = await database.PlayListHasTracks
                .Where(link => link.PlayListId == playListId)
                .OrderBy(link => link.Position)
                .ToListAsync(Token);
            Assert.Equal([duplicatedTrackId, trackId], links.Select(link => link.TrackId));
            Assert.Equal([0, 1], links.Select(link => link.Position));
            Assert.Equal(1, await database.PlayListHasTracks.CountAsync(link => link.PlayListId == otherPlayListId, Token));

            var exception = await Assert.ThrowsAsync<PostgresException>(
                () => InsertLinkAsync(database, playListId, trackId, position: 3));
            Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);

            await migrator.MigrateAsync(PreviousMigration, Token);
            await InsertLinkAsync(database, playListId, trackId, position: 3);
            await database.Database.EnsureDeletedAsync(Token);
        }
    }
}
