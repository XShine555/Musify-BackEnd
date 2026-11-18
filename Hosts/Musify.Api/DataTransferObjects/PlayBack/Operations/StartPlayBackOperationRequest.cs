using System.Text.Json.Serialization;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Starts;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record StartPlayBackOperationRequest(PlayBackContextDto Context, PlayBackStartRequest Start, bool Shuffle = false) : PlayBackOperationRequest
    {
        [JsonIgnore]
        public override PlayBackCommandType Type => PlayBackCommandType.Start;
    }
}
