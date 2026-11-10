using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Models.Contexts
{
    public abstract record PlayBackContext
    {
        public abstract PlayBackContextKind Type { get; }
    }
}
