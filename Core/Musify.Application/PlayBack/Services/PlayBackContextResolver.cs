using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackContextResolver(IDatabase database)
    {
        public const int MaximumItems = 10000;

        public async Task<ErrorOr<List<QueueEntry>> > ResolveAsync(
            long userId,
            PlayBackContext context,
            CancellationToken cancellationToken)
        {
            if (!Enum.IsDefined(context.Type) || context.Type == PlayBackContextType.None)
            {
                return Error.Validation(description: "Unknown playback context.");
            }

            var resolution = await ResolveSourceAsync(userId, context, cancellationToken);

            if (resolution.IsError) return resolution.Errors;

            var entries = resolution.Value;

            if (entries.Count > MaximumItems) return Error.Validation(description: "PlayBack context exceeds the queue limit.");

            return await FilterAvailableEntriesAsync(entries, context.Type, cancellationToken);
        }

        async Task<ErrorOr<List<QueueEntry>>> ResolveSourceAsync(
            long userId,
            PlayBackContext context,
            CancellationToken cancellationToken)
        {
            return context.Type switch
            {
                PlayBackContextType.Playlist => await ResolvePlaylistAsync(userId, ((PlaylistPlayBackContext)context).Id, cancellationToken),
                PlayBackContextType.Album => await ResolveAlbumAsync(((AlbumPlayBackContext)context).Id, cancellationToken),
                PlayBackContextType.Mix => await ResolveMixAsync(userId, ((MixPlayBackContext)context).Id, cancellationToken),
                PlayBackContextType.Favorites => await ResolveFavoritesAsync(userId, cancellationToken),
                PlayBackContextType.Library => await ResolveLibraryAsync(userId, ((LibraryPlayBackContext)context).Sort, cancellationToken),
                PlayBackContextType.Track => ResolveTrack(((TrackPlayBackContext)context).Id),
                PlayBackContextType.Selection => ResolveSelection(((SelectionPlayBackContext)context).TrackIds),
                _ => Error.Validation(description: "Unknown playback context.")
            };
        }

        async Task<ErrorOr<List<QueueEntry>>> ResolvePlaylistAsync(
            long userId,
            Guid playlistId,
            CancellationToken cancellationToken)
        {
            var isAccessible = await database.PlayLists.AnyAsync(playlist =>
                playlist.Id == playlistId
                && playlist.LifeCycleStatus == LifeCycleStatus.Active
                && (playlist.UserId == userId || playlist.Visibility == PlaylistVisibility.Public),
                cancellationToken);

            if (!isAccessible) return Error.NotFound(description: "Playlist is not accessible.");

            return await database.PlayListHasTracks
                .Where(entry => entry.PlayListId == playlistId)
                .OrderBy(entry => entry.Position)
                .ThenBy(entry => entry.Id)
                .Select(entry => new QueueEntry(Guid.NewGuid(), entry.TrackId, entry.Id, entry.Position, PlayBackContextType.Playlist))
                .Take(MaximumItems + 1)
                .ToListAsync(cancellationToken);
        }

        async Task<ErrorOr<List<QueueEntry>>> ResolveAlbumAsync(
            Guid albumId,
            CancellationToken cancellationToken)
        {
            var isAvailable = await database.Albums.AnyAsync(album =>
                album.Id == albumId && album.LifeCycleStatus == LifeCycleStatus.Active,
                cancellationToken);

            if (!isAvailable) return Error.NotFound(description: "Album is not available.");

            return await database.AlbumHasTracks
                .Where(entry => entry.AlbumId == albumId)
                .OrderBy(entry => entry.TrackNumber)
                .ThenBy(entry => entry.Id)
                .Select(entry => new QueueEntry(Guid.NewGuid(), entry.TrackId, entry.Id, entry.TrackNumber, PlayBackContextType.Album))
                .Take(MaximumItems + 1)
                .ToListAsync(cancellationToken);
        }

        async Task<ErrorOr<List<QueueEntry>>> ResolveMixAsync(
            long userId,
            Guid mixId,
            CancellationToken cancellationToken)
        {
            var isAccessible = await database.Mixes.AnyAsync(mix =>
                mix.Id == mixId && mix.UserId == userId,
                cancellationToken);

            if (!isAccessible) return Error.NotFound(description: "Mix is not accessible.");

            return await database.MixItems
                .Where(entry => entry.MixId == mixId)
                .OrderBy(entry => entry.Position)
                .ThenBy(entry => entry.Id)
                .Select(entry => new QueueEntry(Guid.NewGuid(), entry.TrackId, entry.Id, entry.Position, PlayBackContextType.Mix))
                .Take(MaximumItems + 1)
                .ToListAsync(cancellationToken);
        }

        async Task<ErrorOr<List<QueueEntry>>> ResolveFavoritesAsync(
            long userId,
            CancellationToken cancellationToken)
        {
            var trackIds = await database.TrackLikes
                .Where(like => like.UserId == userId)
                .OrderByDescending(like => like.CreatedAt)
                .ThenBy(like => like.Id)
                .Select(like => like.TrackId)
                .Take(MaximumItems + 1)
                .ToListAsync(cancellationToken);

            return CreateEntries(trackIds, PlayBackContextType.Favorites);
        }

        async Task<ErrorOr<List<QueueEntry>>> ResolveLibraryAsync(
            long userId,
            LibrarySort sort,
            CancellationToken cancellationToken)
        {
            if (sort != LibrarySort.Title && sort != LibrarySort.Newest) return Error.Validation(description: "Unsupported library sort.");

            var library = database.UserHasTracks.Where(entry => entry.UserId == userId);
            var orderedLibrary = sort == LibrarySort.Newest
                ? library.OrderByDescending(entry => entry.Track.CreatedAt).ThenBy(entry => entry.TrackId)
                : library.OrderBy(entry => entry.Track.Title).ThenBy(entry => entry.TrackId);

            var trackIds = await orderedLibrary
                .Select(entry => entry.TrackId)
                .Take(MaximumItems + 1)
                .ToListAsync(cancellationToken);

            return CreateEntries(trackIds, PlayBackContextType.Library);
        }

        static ErrorOr<List<QueueEntry>> ResolveTrack(Guid trackId)
        {
            if (trackId == Guid.Empty) return Error.Validation(description: "A track ID is required.");

            return CreateEntries([trackId], PlayBackContextType.Track);
        }

        static ErrorOr<List<QueueEntry>> ResolveSelection(IReadOnlyList<Guid> trackIds)
        {
            if (trackIds.Count > MaximumItems) return Error.Validation(description: "A bounded track selection is required.");

            return CreateEntries(trackIds, PlayBackContextType.Selection);
        }

        async Task<ErrorOr<List<QueueEntry>>> FilterAvailableEntriesAsync(
            List<QueueEntry> entries,
            PlayBackContextType contextType,
            CancellationToken cancellationToken)
        {
            var trackIds = entries.Select(entry => entry.TrackId).Distinct().ToArray();
            var availableTrackIds = await database.Tracks
                .Where(track => trackIds.Contains(track.Id)
                    && track.LifeCycleStatus == LifeCycleStatus.Active
                    && track.Audio.TranscodeStatus == ProcessingStatus.Completed)
                .Select(track => track.Id)
                .ToListAsync(cancellationToken);

            var availableTracks = availableTrackIds.ToHashSet();
            var containsUnavailableTracks = entries.Any(entry => !availableTracks.Contains(entry.TrackId));

            if ((contextType == PlayBackContextType.Track || contextType == PlayBackContextType.Selection)
                && containsUnavailableTracks)
            {
                return Error.Validation(description: "Selection contains unavailable tracks.");
            }

            return entries.Where(entry => availableTracks.Contains(entry.TrackId)).ToList();
        }

        static List<QueueEntry> CreateEntries(IEnumerable<Guid> trackIds, PlayBackContextType origin)
        {
            return trackIds
                .Select((trackId, index) => new QueueEntry(Guid.NewGuid(), trackId, null, index, origin))
                .ToList();
        }
    }
}
