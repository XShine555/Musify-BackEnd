using System.Linq.Expressions;
using Musify.Application.Mixes.Responses;
using Musify.Domain.Entities.Mixes;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Mixes
{
    static class MixProjection
    {
        /// <summary>Leaves out the tracks that are not active.</summary>
        public static readonly Expression<Func<Mix, MixApplicationResponse>> ToResponse =
            mix => new MixApplicationResponse(
                mix.Id,
                mix.Title,
                mix.Subtitle,
                mix.Kind,
                mix.Items.Count(item => item.Track.LifeCycleStatus == LifeCycleStatus.Active),
                mix.Items
                    .Where(item => item.Track.LifeCycleStatus == LifeCycleStatus.Active)
                    .OrderBy(item => item.Position)
                    .Select(item => new MixItemApplicationResponse(
                        item.TrackId,
                        item.Track.Title,
                        item.Track.Owner.Name,
                        item.Track.DurationSeconds,
                        item.Track.ListeningHistories.Count(listen => listen.IsCounted)))
                    .ToList());
    }
}
