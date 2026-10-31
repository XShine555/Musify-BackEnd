using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record SeekPlayBackOperation(Guid ExpectedEntryId, double PositionSeconds) : PlayBackOperation
    {
        [JsonIgnore]
        public override PlayBackCommandType Type => PlayBackCommandType.Seek;
    }
}
