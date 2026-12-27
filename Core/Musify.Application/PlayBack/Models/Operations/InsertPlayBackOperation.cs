using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record InsertPlayBackOperation(PlayBackContext Context, QueuePlacement Placement) : PlayBackOperation;
}
