using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record CheckpointPlayBackOperationRequest(Guid ExpectedEntryId, double PositionSeconds, bool IsPlaying) : PlayBackOperationRequest
    {
        [JsonIgnore]
        public override PlayBackCommandType Type => PlayBackCommandType.Checkpoint;
    }
}
