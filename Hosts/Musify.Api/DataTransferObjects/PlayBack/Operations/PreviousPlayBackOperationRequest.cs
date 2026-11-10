using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record PreviousPlayBackOperationRequest() : PlayBackOperationRequest
    {
        [JsonIgnore]
        public override PlayBackCommandType Type => PlayBackCommandType.Previous;
    }
}
