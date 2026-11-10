using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record TakeOverPlayBackOperation() : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.TakeOver;
    }
}
