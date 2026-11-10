using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Models.Contexts
{
    public sealed record SelectionPlayBackContext(IReadOnlyList<Guid> TrackIds) : PlayBackContext
    {
        public override PlayBackContextKind Type => PlayBackContextKind.Selection;
    }
}
