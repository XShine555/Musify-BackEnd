using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public abstract record PlayBackOperation
    {
        public abstract PlayBackCommandType Type { get; }
    }
}
