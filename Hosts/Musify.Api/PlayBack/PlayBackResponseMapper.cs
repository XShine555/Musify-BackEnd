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

        static PlayBackContextDto ToResponse(PlayBackContext value) => value switch
        {
            PlaylistPlayBackContext playList => new PlaylistPlayBackContextDto(playList.Id),
            AlbumPlayBackContext album => new AlbumPlayBackContextDto(album.Id),
            MixPlayBackContext mix => new MixPlayBackContextDto(mix.Id),
            TrackPlayBackContext track => new TrackPlayBackContextDto(track.Id),
            LibraryPlayBackContext library => new LibraryPlayBackContextDto(library.Sort),
            SelectionPlayBackContext selection => new SelectionPlayBackContextDto(selection.TrackIds.ToArray()),
            FavoritesPlayBackContext => new FavoritesPlayBackContextDto(),
            _ => throw new ArgumentOutOfRangeException(nameof(value), "UnSupported PlayBack context.")
        };
    }
}
