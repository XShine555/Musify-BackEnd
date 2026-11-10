using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record MovePlayBackOperation(Guid EntryId, Guid BeforeEntryId) : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.Move;
    }
}
