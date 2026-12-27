using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Musify.Application.Contracts;
using Musify.Domain.Entities.Administration;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Listening;
using Musify.Domain.Entities.Mixes;
using Musify.Domain.Entities.Notifications;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Jobs;
using Npgsql;
using AppIDatabase = Musify.Application.Contracts.IDatabase;

namespace Musify.Infrastructure.Persistence
{
    public class Database(DatabaseConfiguration configuration, AuditableEntityInterceptor auditInterceptor)
        : DbContext, AppIDatabase
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder
                .UseNpgsql(configuration.ConnectionString, o => o.MapEnum<Genre>("genre"))
                .AddInterceptors(auditInterceptor);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.AddInboxStateEntity();
            modelBuilder.AddOutboxMessageEntity();
            modelBuilder.AddOutboxStateEntity();

            modelBuilder.ApplyConfigurationsFromAssembly(typeof(Database).Assembly);
        }

        public DbSet<PlayBackSession> PlayBackSessions => Set<PlayBackSession>();

        public DbSet<PlayBackQueueEntry> PlayBackQueueEntries => Set<PlayBackQueueEntry>();

        public DbSet<PlayBackContextSelectionTrack> PlayBackContextSelectionTracks => Set<PlayBackContextSelectionTrack>();

        public DbSet<PlayBackAutoplayTrack> PlayBackAutoplayTracks => Set<PlayBackAutoplayTrack>();

        public DbSet<PlayBackCommandReceipt> PlayBackCommandReceipts => Set<PlayBackCommandReceipt>();

        public DbSet<PlayBackDevice> PlayBackDevices => Set<PlayBackDevice>();

        public DbSet<User> Users => Set<User>();

        public DbSet<Track> Tracks => Set<Track>();

        public DbSet<PlayList> PlayLists => Set<PlayList>();

        public DbSet<Album> Albums => Set<Album>();

        public DbSet<AlbumHasTrack> AlbumHasTracks => Set<AlbumHasTrack>();

        public DbSet<UserHasTrack> UserHasTracks => Set<UserHasTrack>();

        public DbSet<PlayListHasTrack> PlayListHasTracks => Set<PlayListHasTrack>();

        public DbSet<Mix> Mixes => Set<Mix>();

        public DbSet<MixItem> MixItems => Set<MixItem>();

        public DbSet<UploadIntent> UploadIntents => Set<UploadIntent>();

        public DbSet<ListeningHistory> ListeningHistories => Set<ListeningHistory>();

        public DbSet<TrackLike> TrackLikes => Set<TrackLike>();

        public DbSet<TrackTag> TrackTags => Set<TrackTag>();

        public DbSet<UserFollow> UserFollows => Set<UserFollow>();

        public DbSet<AdminActivity> AdminActivities => Set<AdminActivity>();

        public DbSet<StorageUsageSnapshot> StorageUsageSnapshots => Set<StorageUsageSnapshot>();

        public DbSet<TrackCoAuthor> TrackCoAuthors => Set<TrackCoAuthor>();

        public DbSet<PlayListCoAuthor> PlayListCoAuthors => Set<PlayListCoAuthor>();

        public DbSet<Notification> Notifications => Set<Notification>();

        // Only the jobs use it, so it is not part of IDatabase.
        public DbSet<DailyJobRun> DailyJobRuns => Set<DailyJobRun>();

        public async Task<IDatabaseTransaction> BeginTransactionAsync(System.Data.IsolationLevel isolationLevel, CancellationToken cancellationToken)
        {
            var transaction = await Database.BeginTransactionAsync(isolationLevel, cancellationToken);
            return new DatabaseTransaction(transaction);
        }

        public bool IsUniqueConstraintViolation(DbUpdateException exception)
        {
            var postgresException = exception.InnerException as PostgresException;
            return postgresException != null
                && postgresException.SqlState == PostgresErrorCodes.UniqueViolation;
        }

        sealed class DatabaseTransaction(IDbContextTransaction inner) : IDatabaseTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken) =>
                inner.CommitAsync(cancellationToken);

            public ValueTask DisposeAsync() => inner.DisposeAsync();
        }
    }
}
