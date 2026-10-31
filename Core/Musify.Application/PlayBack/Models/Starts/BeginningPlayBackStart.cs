using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Starts
{
    public sealed record BeginningPlayBackStart() : PlayBackStart
    {
        [JsonIgnore]
        public override PlayBackStartType Type => PlayBackStartType.Beginning;
    }
}
