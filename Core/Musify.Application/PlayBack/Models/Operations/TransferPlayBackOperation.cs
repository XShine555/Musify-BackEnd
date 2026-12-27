namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record TransferPlayBackOperation(Guid TargetDeviceId) : PlayBackOperation;
}
