using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record SelectPlayBackOperation(Guid EntryId) : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.Select;
    }
}
