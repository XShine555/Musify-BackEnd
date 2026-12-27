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
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit.Sagas;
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

            var trackProcessing = modelBuilder.Entity<TrackProcessingState>();
            trackProcessing.HasKey(state => state.CorrelationId);
            trackProcessing.Property(state => state.CorrelationId).ValueGeneratedNever();
            trackProcessing.Property(state => state.CurrentState).HasMaxLength(64);

            modelBuilder.Entity<Track>()
                .OwnsOne(track => track.Pictures, pictures =>
                {
                    pictures.Property(p => p.OriginalName).HasColumnName("OriginalPictureName").HasMaxLength(64);
                    pictures.Property(p => p.OriginalKey).HasColumnName("OriginalPictureKey").HasMaxLength(512);
                    pictures.Property(p => p.SmallName).HasColumnName("SmallPictureName").HasMaxLength(64);
                    pictures.Property(p => p.MediumName).HasColumnName("MediumPictureName").HasMaxLength(64);
                    pictures.Property(p => p.LargeName).HasColumnName("LargePictureName").HasMaxLength(64);
                    pictures.Property(p => p.ProcessingStatus).HasColumnName("PicturesProcessingStatus");
                });
            modelBuilder.Entity<Track>().Navigation(track => track.Pictures).IsRequired();

            modelBuilder.Entity<Track>()
                .OwnsOne(track => track.Audio, audio =>
                {
                    audio.Property(a => a.OriginalName).HasColumnName("OriginalAudioName").HasMaxLength(64);
                    audio.Property(a => a.OriginalKey).HasColumnName("OriginalAudioKey").HasMaxLength(512);
                    audio.Property(a => a.FolderName).HasColumnName("AudioFolderName").HasMaxLength(64);
                    audio.Property(a => a.TranscodeStatus).HasColumnName("AudioTranscodeProcessingStatus");
                });
            modelBuilder.Entity<Track>().Navigation(track => track.Audio).IsRequired();

            modelBuilder.Entity<Track>()
                .HasOne(track => track.Owner)
                .WithMany()
                .HasForeignKey(track => track.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PlayList>()
                .Property(playList => playList.Visibility)
                .HasDefaultValue(PlaylistVisibility.Private);

            modelBuilder.Entity<PlayList>()
                .HasIndex(playList => playList.FeaturedAt)
                .HasFilter("\"FeaturedAt\" IS NOT NULL");

            modelBuilder.Entity<PlayList>()
                .OwnsOne(playList => playList.Pictures, pictures =>
                {
                    pictures.Property(p => p.OriginalName).HasColumnName("OriginalPictureName").HasMaxLength(64).IsRequired(required: false);
                    pictures.Property(p => p.OriginalKey).HasColumnName("OriginalPictureKey").HasMaxLength(512);
                    pictures.Property(p => p.SmallName).HasColumnName("SmallPictureName").HasMaxLength(64).IsRequired(required: false);
                    pictures.Property(p => p.MediumName).HasColumnName("MediumPictureName").HasMaxLength(64).IsRequired(required: false);
                    pictures.Property(p => p.LargeName).HasColumnName("LargePictureName").HasMaxLength(64).IsRequired(required: false);
                });
            modelBuilder.Entity<PlayList>().Navigation(playList => playList.Pictures).IsRequired(required: false);

            modelBuilder.Entity<Album>()
                .OwnsOne(album => album.Pictures, pictures =>
                {
                    pictures.Property(p => p.OriginalName).HasColumnName("OriginalPictureName").HasMaxLength(64);
                    pictures.Property(p => p.OriginalKey).HasColumnName("OriginalPictureKey").HasMaxLength(512);
                    pictures.Property(p => p.SmallName).HasColumnName("SmallPictureName").HasMaxLength(64);
                    pictures.Property(p => p.MediumName).HasColumnName("MediumPictureName").HasMaxLength(64);
                    pictures.Property(p => p.LargeName).HasColumnName("LargePictureName").HasMaxLength(64);
                });
            modelBuilder.Entity<Album>().Navigation(album => album.Pictures).IsRequired(required: false);

            modelBuilder.Entity<Album>()
                .HasOne(album => album.Owner)
                .WithMany()
                .HasForeignKey(album => album.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AlbumHasTrack>()
                .HasOne(albumTrack => albumTrack.Album)
                .WithMany(album => album.AlbumTracks)
                .HasForeignKey(albumTrack => albumTrack.AlbumId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<AlbumHasTrack>()
                .HasOne(albumTrack => albumTrack.Track)
                .WithMany(track => track.AlbumTracks)
                .HasForeignKey(albumTrack => albumTrack.TrackId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<AlbumHasTrack>()
                .HasIndex(albumTrack => new { albumTrack.AlbumId, albumTrack.TrackId })
                .IsUnique();

            modelBuilder.Entity<PlayListHasTrack>()
                .HasIndex(playListTrack => new { playListTrack.PlayListId, playListTrack.TrackId })
                .IsUnique();

            modelBuilder.Entity<UserHasTrack>()
                .HasIndex(userTrack => new { userTrack.UserId, userTrack.TrackId })
                .IsUnique();

            modelBuilder.Entity<ListeningHistory>()
                .HasIndex(history => new { history.UserId, history.ListenedAt });

            // Not filtered by IsCounted: deleting a track also has to find its uncounted listens.
            modelBuilder.Entity<ListeningHistory>()
                .HasIndex(history => new { history.TrackId, history.IsCounted });

            modelBuilder.Entity<Mix>()
                .HasIndex(mix => new { mix.UserId, mix.Position });

            modelBuilder.Entity<MixItem>()
                .HasOne(item => item.Mix)
                .WithMany(mix => mix.Items)
                .HasForeignKey(item => item.MixId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<MixItem>()
                .HasOne(item => item.Track)
                .WithMany()
                .HasForeignKey(item => item.TrackId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<MixItem>()
                .HasIndex(item => new { item.MixId, item.Position });

            modelBuilder.Entity<TrackLike>()
                .HasIndex(like => new { like.UserId, like.TrackId })
                .IsUnique();

            modelBuilder.Entity<TrackTag>()
                .HasOne(trackTag => trackTag.Track)
                .WithMany(track => track.Tags)
                .HasForeignKey(trackTag => trackTag.TrackId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TrackTag>()
                .HasIndex(trackTag => new { trackTag.TrackId, trackTag.Tag })
                .IsUnique();

            modelBuilder.Entity<TrackTag>()
                .HasIndex(trackTag => new { trackTag.Tag, trackTag.TrackId });

            modelBuilder.Entity<UserFollow>()
                .HasOne(follow => follow.Follower)
                .WithMany()
                .HasForeignKey(follow => follow.FollowerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserFollow>()
                .HasOne(follow => follow.Followed)
                .WithMany()
                .HasForeignKey(follow => follow.FollowedId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserFollow>()
                .HasIndex(follow => new { follow.FollowerId, follow.FollowedId })
                .IsUnique();

            modelBuilder.Entity<TrackCoAuthor>()
                .HasOne(coAuthor => coAuthor.Track)
                .WithMany(track => track.CoAuthors)
                .HasForeignKey(coAuthor => coAuthor.TrackId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TrackCoAuthor>()
                .HasOne(coAuthor => coAuthor.User)
                .WithMany()
                .HasForeignKey(coAuthor => coAuthor.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TrackCoAuthor>()
                .HasOne(coAuthor => coAuthor.InvitedByUser)
                .WithMany()
                .HasForeignKey(coAuthor => coAuthor.InvitedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TrackCoAuthor>()
                .HasIndex(coAuthor => new { coAuthor.TrackId, coAuthor.UserId })
                .IsUnique();

            modelBuilder.Entity<TrackCoAuthor>()
                .HasIndex(coAuthor => new { coAuthor.UserId, coAuthor.Status });

            modelBuilder.Entity<PlayListCoAuthor>()
                .HasOne(coAuthor => coAuthor.PlayList)
                .WithMany(playList => playList.CoAuthors)
                .HasForeignKey(coAuthor => coAuthor.PlayListId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PlayListCoAuthor>()
                .HasOne(coAuthor => coAuthor.User)
                .WithMany()
                .HasForeignKey(coAuthor => coAuthor.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PlayListCoAuthor>()
                .HasOne(coAuthor => coAuthor.InvitedByUser)
                .WithMany()
                .HasForeignKey(coAuthor => coAuthor.InvitedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PlayListCoAuthor>()
                .HasIndex(coAuthor => new { coAuthor.PlayListId, coAuthor.UserId })
                .IsUnique();

            modelBuilder.Entity<PlayListCoAuthor>()
                .HasIndex(coAuthor => new { coAuthor.UserId, coAuthor.Status });

            var playListProcessing = modelBuilder.Entity<PlayListProcessingState>();
            playListProcessing.HasKey(state => state.CorrelationId);
            playListProcessing.Property(state => state.CorrelationId).ValueGeneratedNever();
            playListProcessing.Property(state => state.CurrentState).HasMaxLength(64);

            var albumProcessing = modelBuilder.Entity<AlbumProcessingState>();
            albumProcessing.HasKey(state => state.CorrelationId);
            albumProcessing.Property(state => state.CorrelationId).ValueGeneratedNever();
            albumProcessing.Property(state => state.CurrentState).HasMaxLength(64);

            modelBuilder.Entity<AdminActivity>()
                .HasOne(activity => activity.Actor)
                .WithMany()
                .HasForeignKey(activity => activity.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AdminActivity>()
                .HasIndex(activity => activity.OccurredAt);

            modelBuilder.Entity<AdminActivity>()
                .HasIndex(activity => new { activity.ResourceKind, activity.ResourceId });

            modelBuilder.Entity<StorageUsageSnapshot>()
                .HasIndex(snapshot => snapshot.MeasuredAt);

            modelBuilder.Entity<Notification>()
                .HasOne(notification => notification.Recipient)
                .WithMany()
                .HasForeignKey(notification => notification.RecipientUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Notification>()
                .HasOne(notification => notification.Actor)
                .WithMany()
                .HasForeignKey(notification => notification.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Notification>()
                .HasIndex(notification => new { notification.RecipientUserId, notification.CreatedAt });

            modelBuilder.Entity<PlayBackCommandReceipt>()
                .HasIndex(receipt => receipt.CreatedAt);

            modelBuilder.Entity<PlayBackCommandReceipt>()
                .Property(receipt => receipt.UpdatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");

            modelBuilder.Entity<PlayBackSession>()
                .HasKey(session => session.UserId);
            modelBuilder.Entity<PlayBackSession>()
                .Property(session => session.Version)
                .IsConcurrencyToken();
            modelBuilder.Entity<PlayBackSession>()
                .Property(session => session.ContextType)
                .HasConversion<int>();
            modelBuilder.Entity<PlayBackSession>()
                .Property(session => session.ContextLibrarySort)
                .HasConversion<int>();
            modelBuilder.Entity<PlayBackSession>()
                .Property(session => session.IsAutoplayEnabled)
                .HasDefaultValue(true);

            modelBuilder.Entity<PlayBackQueueEntry>()
                .HasKey(entry => entry.Id);
            modelBuilder.Entity<PlayBackQueueEntry>()
                .HasIndex(entry => new { entry.UserId, entry.Position });
            modelBuilder.Entity<PlayBackQueueEntry>()
                .Property(entry => entry.Section)
                .HasDefaultValue(PlayBackQueueSection.Context);
            modelBuilder.Entity<PlayBackQueueEntry>()
                .Property(entry => entry.IsPlayed)
                .HasDefaultValue(false);
            modelBuilder.Entity<PlayBackQueueEntry>()
                .HasOne<PlayBackSession>()
                .WithMany()
                .HasForeignKey(entry => entry.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PlayBackContextSelectionTrack>()
                .HasKey(entry => new { entry.UserId, entry.Position });
            modelBuilder.Entity<PlayBackContextSelectionTrack>()
                .HasOne<PlayBackSession>()
                .WithMany()
                .HasForeignKey(entry => entry.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PlayBackAutoplayTrack>()
                .HasKey(suggested => new { suggested.UserId, suggested.TrackId });
            modelBuilder.Entity<PlayBackAutoplayTrack>()
                .HasOne<PlayBackSession>()
                .WithMany()
                .HasForeignKey(suggested => suggested.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<PlayBackAutoplayTrack>()
                .HasOne<Track>()
                .WithMany()
                .HasForeignKey(suggested => suggested.TrackId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PlayBackDevice>()
                .HasKey(device => new { device.UserId, device.DeviceId });
            modelBuilder.Entity<PlayBackDevice>()
                .Property(device => device.Type)
                .HasConversion<int>();
            modelBuilder.Entity<PlayBackDevice>()
                .HasIndex(device => device.LastSeenAt);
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
