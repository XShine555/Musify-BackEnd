using System.Text.Json.Serialization;
using Musify.Api.Serialization;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.DataTransferObjects.PlayBack.Contexts
{
    public sealed record LibraryPlayBackContextDto(
        [property: JsonConverter(typeof(StrictStringEnumConverter<PlayBackLibrarySort>))]
        PlayBackLibrarySort Sort = PlayBackLibrarySort.Title) : PlayBackContextDto
    {
        [JsonIgnore]
        public override PlayBackContextKind Type => PlayBackContextKind.Library;
    }
}
