using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Contexts
{
    public sealed record SelectionPlayBackContext(IReadOnlyList<Guid> TrackIds) : PlayBackContext
    {
        [JsonIgnore]
        public override PlayBackContextType Type => PlayBackContextType.Selection;
    }
}
