using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Starts;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record StartPlayBackOperation(PlayBackContext Context, PlayBackStart Start, bool Shuffle = false) : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.Start;
    }
}
