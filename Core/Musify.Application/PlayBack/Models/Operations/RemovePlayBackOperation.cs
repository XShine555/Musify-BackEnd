using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record RemovePlayBackOperation(Guid EntryId) : PlayBackOperation
    {
        [JsonIgnore]
        public override PlayBackCommandType Type => PlayBackCommandType.Remove;
    }
}
