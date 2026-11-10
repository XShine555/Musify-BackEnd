using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Models.Contexts
{
    public sealed record TrackPlayBackContext(Guid Id) : PlayBackContext
    {
        public override PlayBackContextKind Type => PlayBackContextKind.Track;
    }
}
