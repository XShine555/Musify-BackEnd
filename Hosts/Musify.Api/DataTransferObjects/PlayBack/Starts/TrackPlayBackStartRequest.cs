using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Starts
{
    public sealed record TrackPlayBackStartRequest(Guid TrackId) : PlayBackStartRequest
    {
        [JsonIgnore]
        public override PlayBackStartType Type => PlayBackStartType.Track;
    }
}
