using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Extensions;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackContextResolver(
        IDatabase database,
        PlayListAccess playListAccess,
        PlayBackConfiguration configuration)
    {
        public async Task<PlayBackEntriesResult> ResolveAsync(
            long userId,
            PlayBackContext context,
            CancellationToken cancellationToken)
        {
            var resolution = await ResolveSourceAsync(userId, context, cancellationToken);

            if (resolution is not List<QueueEntry> entries)
                return resolution;

            if (entries.Count > configuration.MaximumItems)
            {
                return new ValidationFailed("PlayBack context exceeds the queue limit.");
            }

            return await FilterAvailableEntriesAsync(entries, context.Type, cancellationToken);
        }

        async Task<PlayBackEntriesResult> ResolveSourceAsync(
            long userId,
            PlayBackContext context,
            CancellationToken cancellationToken)
        {
            return context.Type switch
            {
                PlayBackContextKind.Playlist => await ResolvePlaylistAsync(userId, ((PlaylistPlayBackContext)context).Id, cancellationToken),
                PlayBackContextKind.Album => await ResolveAlbumAsync(((AlbumPlayBackContext)context).Id, cancellationToken),
                PlayBackContextKind.Mix => await ResolveMixAsync(userId, ((MixPlayBackContext)context).Id, cancellationToken),
                PlayBackContextKind.Favorites => await ResolveFavoritesAsync(userId, cancellationToken),
                PlayBackContextKind.Library => await ResolveLibraryAsync(userId, ((LibraryPlayBackContext)context).Sort, cancellationToken),
                PlayBackContextKind.Track => CreateEntries([((TrackPlayBackContext)context).Id], PlayBackEntryOrigin.Track),
                PlayBackContextKind.Selection => ResolveSelection(((SelectionPlayBackContext)context).TrackIds),
                _ => throw new ArgumentOutOfRangeException(nameof(context), "Unsupported playback context.")
            };
        }

        async Task<PlayBackEntriesResult> ResolvePlaylistAsync(
            long userId,
            Guid playlistId,
            CancellationToken cancellationToken)
        {
            var playList = await database.PlayLists
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    candidate => candidate.Id == playlistId && candidate.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (playList == null)
                return new NotFound("PlayList is not accessible.");

            if (!await playListAccess.CanViewAsync(playList, userId, cancellationToken))
                return new NotFound("PlayList is not accessible.");

            return await database.PlayListHasTracks
                .Where(entry => entry.PlayListId == playlistId)
                .OrderBy(entry => entry.Position)
                .ThenBy(entry => entry.Id)
                .Select(entry => new QueueEntry(Guid.NewGuid(), entry.TrackId, entry.Id, entry.Position, PlayBackEntryOrigin.Playlist))
                .Take(configuration.MaximumItems + 1)
                .ToListAsync(cancellationToken);
        }

        async Task<PlayBackEntriesResult> ResolveAlbumAsync(
            Guid albumId,
            CancellationToken cancellationToken)
        {
            var isAvailable = await database.Albums.AnyAsync(album =>
                album.Id == albumId && album.LifeCycleStatus == LifeCycleStatus.Active,
                cancellationToken);

            if (!isAvailable)
                return new NotFound("Album is not available.");

            return await database.AlbumHasTracks
                .Where(entry => entry.AlbumId == albumId)
                .OrderBy(entry => entry.TrackNumber)
                .ThenBy(entry => entry.Id)
                .Select(entry => new QueueEntry(Guid.NewGuid(), entry.TrackId, entry.Id, entry.TrackNumber, PlayBackEntryOrigin.Album))
                .Take(configuration.MaximumItems + 1)
                .ToListAsync(cancellationToken);
        }

        async Task<PlayBackEntriesResult> ResolveMixAsync(
            long userId,
            Guid mixId,
            CancellationToken cancellationToken)
        {
            var isAccessible = await database.Mixes.AnyAsync(mix =>
                mix.Id == mixId && mix.UserId == userId,
                cancellationToken);

            if (!isAccessible)
                return new NotFound("Mix is not accessible.");

            return await database.MixItems
                .Where(entry => entry.MixId == mixId)
                .OrderBy(entry => entry.Position)
                .ThenBy(entry => entry.Id)
                .Select(entry => new QueueEntry(Guid.NewGuid(), entry.TrackId, entry.Id, entry.Position, PlayBackEntryOrigin.Mix))
                .Take(configuration.MaximumItems + 1)
                .ToListAsync(cancellationToken);
        }

        async Task<PlayBackEntriesResult> ResolveFavoritesAsync(
            long userId,
            CancellationToken cancellationToken)
        {
            var trackIds = await database.TrackLikes
                .Where(like => like.UserId == userId)
                .OrderByDescending(like => like.CreatedAt)
                .ThenBy(like => like.Id)
                .Select(like => like.TrackId)
                .Take(configuration.MaximumItems + 1)
                .ToListAsync(cancellationToken);

            return CreateEntries(trackIds, PlayBackEntryOrigin.Favorites);
        }

        async Task<PlayBackEntriesResult> ResolveLibraryAsync(
            long userId,
            PlayBackLibrarySort sort,
            CancellationToken cancellationToken)
        {
            var library = database.UserHasTracks.Where(entry => entry.UserId == userId);
            var orderedLibrary = sort == PlayBackLibrarySort.Newest
                ? library.OrderByDescending(entry => entry.Track.CreatedAt).ThenBy(entry => entry.TrackId)
                : library.OrderBy(entry => entry.Track.Title).ThenBy(entry => entry.TrackId);

            var trackIds = await orderedLibrary
                .Select(entry => entry.TrackId)
                .Take(configuration.MaximumItems + 1)
                .ToListAsync(cancellationToken);

            return CreateEntries(trackIds, PlayBackEntryOrigin.Library);
        }

        PlayBackEntriesResult ResolveSelection(IReadOnlyList<Guid> trackIds)
        {
            if (trackIds.Count > configuration.MaximumItems)
            {
                return new ValidationFailed("A bounded track selection is required.");
            }

            return CreateEntries(trackIds, PlayBackEntryOrigin.Selection);
        }

        async Task<PlayBackEntriesResult> FilterAvailableEntriesAsync(
            List<QueueEntry> entries,
            PlayBackContextKind contextType,
            CancellationToken cancellationToken)
        {
            if (entries.Count == 0)
                return entries;

            var trackIds = entries.Select(entry => entry.TrackId).Distinct().ToArray();
            var availableTrackIds = await database.Tracks
                .WherePlayable()
                .Where(track => trackIds.Contains(track.Id))
                .Select(track => track.Id)
                .ToListAsync(cancellationToken);

            var availableTracks = availableTrackIds.ToHashSet();
            var removedCount = entries.RemoveAll(entry => !availableTracks.Contains(entry.TrackId));
            if (removedCount > 0
                && (contextType == PlayBackContextKind.Track || contextType == PlayBackContextKind.Selection))
            {
                return new ValidationFailed("Selection contains unavailable tracks.");
            }

            return entries;
        }

        static List<QueueEntry> CreateEntries(IEnumerable<Guid> trackIds, PlayBackEntryOrigin origin)
        {
            return trackIds
                .Select((trackId, index) => new QueueEntry(Guid.NewGuid(), trackId, null, index, origin))
                .ToList();
        }
    }
}
