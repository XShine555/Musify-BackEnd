namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record TransferPlayBackOperationRequest(Guid TargetDeviceId) : PlayBackOperationRequest;
}
