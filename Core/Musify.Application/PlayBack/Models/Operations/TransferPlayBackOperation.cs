using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record TransferPlayBackOperation(Guid TargetDeviceId) : PlayBackOperation
    {
        public override PlayBackCommandType Type => PlayBackCommandType.Transfer;
    }
}
