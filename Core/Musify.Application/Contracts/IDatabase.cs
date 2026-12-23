using Microsoft.EntityFrameworkCore;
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

namespace Musify.Application.Contracts
{
    public interface IDatabase
    {
        DbSet<PlayBackSession> PlayBackSessions { get; }

        DbSet<PlayBackQueueEntry> PlayBackQueueEntries { get; }

        DbSet<PlayBackContextSelectionTrack> PlayBackContextSelectionTracks { get; }

        DbSet<PlayBackAutoplayTrack> PlayBackAutoplayTracks { get; }

        DbSet<PlayBackCommandReceipt> PlayBackCommandReceipts { get; }

        DbSet<PlayBackDevice> PlayBackDevices { get; }

        DbSet<User> Users { get; }

        DbSet<PlayList> PlayLists { get; }

        DbSet<Album> Albums { get; }

        DbSet<AlbumHasTrack> AlbumHasTracks { get; }

        DbSet<Track> Tracks { get; }

        DbSet<UserHasTrack> UserHasTracks { get; }

        DbSet<PlayListHasTrack> PlayListHasTracks { get; }

        DbSet<Mix> Mixes { get; }

        DbSet<MixItem> MixItems { get; }

        DbSet<Upload> Uploads { get; }

        DbSet<UploadIntent> UploadIntents { get; }

        DbSet<ListeningHistory> ListeningHistories { get; }

        DbSet<TrackLike> TrackLikes { get; }

        DbSet<TrackTag> TrackTags { get; }

        DbSet<UserFollow> UserFollows { get; }

        DbSet<AdminActivity> AdminActivities { get; }

        DbSet<StorageUsageSnapshot> StorageUsageSnapshots { get; }

        DbSet<TrackCoAuthor> TrackCoAuthors { get; }

        DbSet<PlayListCoAuthor> PlayListCoAuthors { get; }

        DbSet<Notification> Notifications { get; }

        Task<IDatabaseTransaction> BeginTransactionAsync(System.Data.IsolationLevel isolationLevel, CancellationToken cancellationToken);

        Task<int> SaveChangesAsync(CancellationToken cancellationToken);

        bool IsUniqueConstraintViolation(DbUpdateException exception);
    }
}
