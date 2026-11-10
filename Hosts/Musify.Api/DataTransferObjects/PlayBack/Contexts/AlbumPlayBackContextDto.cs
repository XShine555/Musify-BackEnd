using System.Text.Json.Serialization;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.DataTransferObjects.PlayBack.Contexts
{
    public sealed record AlbumPlayBackContextDto(Guid Id) : PlayBackContextDto
    {
        [JsonIgnore]
        public override PlayBackContextKind Type => PlayBackContextKind.Album;
    }
}
