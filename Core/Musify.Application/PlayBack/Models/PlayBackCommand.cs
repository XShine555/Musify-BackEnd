using Musify.Application.PlayBack.Models.Operations;

namespace Musify.Application.PlayBack.Models
{
    public record PlayBackCommand(
        Guid CommandId,
        long ExpectedVersion,
        Guid DeviceId,
        PlayBackOperation Operation);
}
