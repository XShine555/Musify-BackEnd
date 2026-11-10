using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Models.Contexts
{
    public sealed record LibraryPlayBackContext(
        PlayBackLibrarySort Sort = PlayBackLibrarySort.Title) : PlayBackContext
    {
        public override PlayBackContextKind Type => PlayBackContextKind.Library;
    }
}
