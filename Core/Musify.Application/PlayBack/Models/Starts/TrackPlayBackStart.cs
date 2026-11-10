using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Starts
{
    public sealed record TrackPlayBackStart(Guid TrackId) : PlayBackStart
    {
        public override PlayBackStartType Type => PlayBackStartType.Track;
    }
}
