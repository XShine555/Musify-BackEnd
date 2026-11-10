using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record CheckpointPlayBackOperation(Guid ExpectedEntryId, double PositionSeconds, bool IsPlaying) : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.Checkpoint;
    }
}
