using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Models.Contexts
{
    public sealed record MixPlayBackContext(Guid Id) : PlayBackContext
    {
        public override PlayBackContextKind Type => PlayBackContextKind.Mix;
    }
}
