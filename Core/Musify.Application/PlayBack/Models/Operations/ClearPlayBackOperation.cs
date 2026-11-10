using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record ClearPlayBackOperation() : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.Clear;
    }
}
