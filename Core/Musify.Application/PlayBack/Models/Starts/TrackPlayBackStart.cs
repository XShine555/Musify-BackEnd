using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Starts
{
    public sealed record TrackPlayBackStart(Guid TrackId) : PlayBackStart
    {
        [JsonIgnore]
        public override PlayBackStartType Type => PlayBackStartType.Track;
    }
}
