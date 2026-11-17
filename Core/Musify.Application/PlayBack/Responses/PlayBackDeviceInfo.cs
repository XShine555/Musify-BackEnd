using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Responses
{
    public record PlayBackDeviceInfo(Guid Id, string Name, PlayBackDeviceType Type, bool IsActive);
}
