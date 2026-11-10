using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record SetPlayingPlayBackOperation(Guid ExpectedEntryId, bool IsPlaying) : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.SetPlaying;
    }
}
