using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record EndedPlayBackOperation(Guid ExpectedEntryId) : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.Ended;
    }
}
