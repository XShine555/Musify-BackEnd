using System.Globalization;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Responses;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.PlayBack
{
    public static class PlayBackResponseMapper
    {
        public static PlayBackSnapshotResponse ToResponse(PlayBackSnapShot value) => new PlayBackSnapshotResponse(
            value.Version,
            ToResponse(value.State),
            value.Tracks.Select(track => new QueueTrackResponse(
                track.Id, track.Title, track.Artist, track.ArtistUserId.ToString(CultureInfo.InvariantCulture), track.DurationSeconds)).ToArray(),
            value.ContextTitle);

        public static PlayBackDeviceResponse ToResponse(PlayBackDeviceInfo value) =>
            new PlayBackDeviceResponse(value.Id, value.Name, value.Type, value.IsActive);

        public static PlayBackStateResponse ToResponse(PlayBackState value) => new PlayBackStateResponse(
            value.Items.Select(entry => new QueueEntryResponse(
                entry.Id,
                entry.TrackId,
                entry.SourceItemId,
                entry.OriginalOrder,
                entry.Origin,
                IsPriority: entry.Section == PlayBackQueueSection.Manual,
                entry.Section)).ToArray(),
            value.CurrentEntryId,
            value.Context == null ? null : ToResponse(value.Context),
            value.Shuffle, value.Repeat, value.IsAutoplayEnabled, value.ActiveDeviceId, value.UpdatedAt,
            value.PositionSeconds, value.PositionRevision, value.IsPlaying);

        static PlayBackContextDto ToResponse(PlayBackContext value) => value.Type switch
        {
            PlayBackContextKind.Playlist => new PlaylistPlayBackContextDto(((PlaylistPlayBackContext)value).Id),
            PlayBackContextKind.Album => new AlbumPlayBackContextDto(((AlbumPlayBackContext)value).Id),
            PlayBackContextKind.Mix => new MixPlayBackContextDto(((MixPlayBackContext)value).Id),
            PlayBackContextKind.Track => new TrackPlayBackContextDto(((TrackPlayBackContext)value).Id),
            PlayBackContextKind.Library => new LibraryPlayBackContextDto(((LibraryPlayBackContext)value).Sort),
            PlayBackContextKind.Selection => new SelectionPlayBackContextDto(((SelectionPlayBackContext)value).TrackIds.ToArray()),
            PlayBackContextKind.Favorites => new FavoritesPlayBackContextDto(),
            _ => throw new ArgumentOutOfRangeException(nameof(value), "UnSupported PlayBack context.")
        };
    }
}
