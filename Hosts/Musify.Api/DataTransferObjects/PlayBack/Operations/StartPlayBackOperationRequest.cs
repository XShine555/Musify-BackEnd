using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Starts;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record StartPlayBackOperationRequest(PlayBackContextDto Context, PlayBackStartRequest Start, bool Shuffle = false) : PlayBackOperationRequest;
}
