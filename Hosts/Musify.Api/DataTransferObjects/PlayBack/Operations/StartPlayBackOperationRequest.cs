using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Api.DataTransferObjects.PlayBack.Starts;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record StartPlayBackOperationRequest(PlayBackContextDto Context, PlayBackStartRequest Start, bool Shuffle = false) : PlayBackOperationRequest
    {
        [JsonIgnore]
        public override PlayBackCommandType Type => PlayBackCommandType.Start;
    }
}
