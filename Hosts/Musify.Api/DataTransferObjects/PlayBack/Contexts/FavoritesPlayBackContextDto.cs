using System.Text.Json.Serialization;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.DataTransferObjects.PlayBack.Contexts
{
    public sealed record FavoritesPlayBackContextDto() : PlayBackContextDto
    {
        [JsonIgnore]
        public override PlayBackContextKind Type => PlayBackContextKind.Favorites;
    }
}
