using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Starts
{
    public abstract record PlayBackStart
    {
        public abstract PlayBackStartType Type { get; }
    }
}
