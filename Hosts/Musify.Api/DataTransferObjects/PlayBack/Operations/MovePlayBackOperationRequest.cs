using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record MovePlayBackOperationRequest(Guid EntryId, Guid BeforeEntryId) : PlayBackOperationRequest
    {
        [JsonIgnore]
        public override PlayBackCommandType Type => PlayBackCommandType.Move;
    }
}
