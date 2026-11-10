using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Mixes;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;

namespace Musify.Domain.ValueObjects.PlayBack
{
    public enum PlayBackEntryOrigin
    {
        Playlist = 1,
        Album = 2,
        Mix = 3,
        Favorites = 4,
        Library = 5,
        Track = 6,
        Selection = 7
    }
}
