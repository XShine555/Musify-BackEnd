using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record NextPlayBackOperation(Guid ExpectedEntryId) : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.Next;
    }
}
