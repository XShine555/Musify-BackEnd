namespace Musify.Application.PlayBack.Models
{
    public sealed record PlayBackCommandMetadata(Guid CommandId, long ExpectedVersion, Guid DeviceId);
}
