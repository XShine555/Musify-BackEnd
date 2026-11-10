using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record RemovePlayBackOperation(Guid EntryId) : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.Remove;
    }
}
