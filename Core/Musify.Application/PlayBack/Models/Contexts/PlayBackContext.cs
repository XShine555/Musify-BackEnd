using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Contexts
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type") ]
    [JsonDerivedType(typeof(PlaylistPlayBackContext), nameof(PlayBackContextType.Playlist)) ]
    [JsonDerivedType(typeof(AlbumPlayBackContext), nameof(PlayBackContextType.Album)) ]
    [JsonDerivedType(typeof(MixPlayBackContext), nameof(PlayBackContextType.Mix)) ]
    [JsonDerivedType(typeof(FavoritesPlayBackContext), nameof(PlayBackContextType.Favorites)) ]
    [JsonDerivedType(typeof(LibraryPlayBackContext), nameof(PlayBackContextType.Library)) ]
    [JsonDerivedType(typeof(TrackPlayBackContext), nameof(PlayBackContextType.Track)) ]
    [JsonDerivedType(typeof(SelectionPlayBackContext), nameof(PlayBackContextType.Selection)) ]
    public abstract record PlayBackContext
    {
        [JsonIgnore]
        public abstract PlayBackContextType Type { get; }
    }
}
