using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record SeekPlayBackOperation(Guid ExpectedEntryId, double PositionSeconds) : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.Seek;
    }
}
