using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Musify.Application.Contracts;
using Musify.Infrastructure.Configuration;
using IDatabase = Musify.Application.Contracts.IDatabase;
using ProductionDatabase = Musify.Infrastructure.Persistence.Database;
using ProductionInterceptor = Musify.Infrastructure.Persistence.AuditableEntityInterceptor;

namespace Musify.Application.Tests.TestSupport
{
    /// <summary>
    /// The production model on an in-memory SQLite database. Only the provider and what depends on it is replaced.
    /// </summary>
    public sealed class TestDatabase : ProductionDatabase, IDatabase
    {
        readonly SqliteConnection _connection;

        readonly QueryTrackingBehavior _trackingBehavior;

        TestDatabase(SqliteConnection connection, QueryTrackingBehavior trackingBehavior)
            : base(
                new DatabaseConfiguration { ConnectionString = connection.ConnectionString },
                new ProductionInterceptor(TimeProvider.System))
        {
            _connection = connection;
            _trackingBehavior = trackingBehavior;
        }

        public static async Task<TestDatabase> CreateAsync()
        {
            var connection = new SqliteConnection("Filename=:memory:");
            await connection.OpenAsync();

            var database = new TestDatabase(connection, QueryTrackingBehavior.TrackAll);
            await database.Database.EnsureCreatedAsync();
            return database;
        }

        /// <summary>Opens a second context on the same data that never returns entities tracked by this one.</summary>
        public TestDatabase OpenReader() => new TestDatabase(_connection, QueryTrackingBehavior.NoTracking);

        // The audit interceptor is left out, so tests can seed their own timestamps.
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder
                .UseSqlite(_connection)
                .UseQueryTrackingBehavior(_trackingBehavior);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            AddMaximumLengthConstraints(modelBuilder);
        }

        // SQLite ignores maximum lengths. Without these constraints a test accepts text that PostgreSQL rejects.
        static void AddMaximumLengthConstraints(ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties())
                {
                    var maximumLength = property.GetMaxLength();
                    if (property.ClrType != typeof(string) || !maximumLength.HasValue)
                        continue;

                    entityType.AddCheckConstraint(
                        $"CK_{entityType.ShortName()}_{property.Name}_MaxLength",
                        $"length(\"{property.GetColumnName()}\") <= {maximumLength.Value}");
                }
            }
        }

        public new async Task<IDatabaseTransaction> BeginTransactionAsync(System.Data.IsolationLevel isolationLevel, CancellationToken cancellationToken)
        {
            var sqliteIsolationLevel = isolationLevel == System.Data.IsolationLevel.RepeatableRead
                ? System.Data.IsolationLevel.Serializable
                : isolationLevel;
            var transaction = await Database.BeginTransactionAsync(sqliteIsolationLevel, cancellationToken);
            return new SqliteDatabaseTransaction(transaction);
        }

        public new bool IsUniqueConstraintViolation(DbUpdateException exception)
        {
            var errorCode = (exception.InnerException as SqliteException)?.SqliteExtendedErrorCode;
            return errorCode == SQLitePCL.raw.SQLITE_CONSTRAINT_PRIMARYKEY
                || errorCode == SQLitePCL.raw.SQLITE_CONSTRAINT_UNIQUE;
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            await _connection.DisposeAsync();
        }

        sealed class SqliteDatabaseTransaction(IDbContextTransaction inner) : IDatabaseTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken) =>
                inner.CommitAsync(cancellationToken);

            public ValueTask DisposeAsync() => inner.DisposeAsync();
        }
    }
}
