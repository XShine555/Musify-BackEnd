using Musify.Application.PlayBack.Models.Operations;

namespace Musify.Application.PlayBack.Models
{
    public record PlayBackCommand(PlayBackCommandMetadata Metadata, PlayBackOperation Operation)
    {
        public PlayBackCommand(
            Guid commandId,
            long expectedVersion,
            Guid deviceId,
            PlayBackOperation operation)
            : this(new PlayBackCommandMetadata(commandId, expectedVersion, deviceId), operation)
        {
        }
    }
}
