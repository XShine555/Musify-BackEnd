using System.Text.Json.Serialization;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.DataTransferObjects.PlayBack.Contexts
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type") ]
    [JsonDerivedType(typeof(PlaylistPlayBackContextDto), nameof(PlayBackContextKind.Playlist)) ]
    [JsonDerivedType(typeof(AlbumPlayBackContextDto), nameof(PlayBackContextKind.Album)) ]
    [JsonDerivedType(typeof(MixPlayBackContextDto), nameof(PlayBackContextKind.Mix)) ]
    [JsonDerivedType(typeof(FavoritesPlayBackContextDto), nameof(PlayBackContextKind.Favorites)) ]
    [JsonDerivedType(typeof(LibraryPlayBackContextDto), nameof(PlayBackContextKind.Library)) ]
    [JsonDerivedType(typeof(TrackPlayBackContextDto), nameof(PlayBackContextKind.Track)) ]
    [JsonDerivedType(typeof(SelectionPlayBackContextDto), nameof(PlayBackContextKind.Selection)) ]
    public abstract record PlayBackContextDto
    {
        [JsonIgnore]
        public abstract PlayBackContextKind Type { get; }
    }
}
