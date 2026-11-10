using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Models.Contexts
{
    public sealed record FavoritesPlayBackContext() : PlayBackContext
    {
        public override PlayBackContextKind Type => PlayBackContextKind.Favorites;
    }
}
