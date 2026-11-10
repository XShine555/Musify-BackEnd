using Musify.Api.DataTransferObjects.PlayBack.Operations;

namespace Musify.Api.DataTransferObjects.PlayBack
{
    public record PlayBackCommandRequest(
        Guid CommandId,
        long ExpectedVersion,
        Guid DeviceId,
        PlayBackOperationRequest Operation);
}
