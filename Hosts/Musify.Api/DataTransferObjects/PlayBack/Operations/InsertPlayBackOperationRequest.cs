using System.Text.Json.Serialization;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record InsertPlayBackOperationRequest(PlayBackContextDto Context, [property: JsonConverter(typeof(Musify.Api.Serialization.StrictStringEnumConverter<QueuePlacement>))] QueuePlacement Placement) : PlayBackOperationRequest
    {
        [JsonIgnore]
        public override PlayBackCommandType Type => PlayBackCommandType.Insert;
    }
}
