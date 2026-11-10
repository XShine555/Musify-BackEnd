using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayBack.Extensions
{
    static class PlayBackTrackQueryExtension
    {
        public static IQueryable<Track> WherePlayable(this IQueryable<Track> tracks) =>
            tracks.Where(track => track.LifeCycleStatus == LifeCycleStatus.Active
                && track.Audio.TranscodeStatus == ProcessingStatus.Completed);
    }
}
