using Musify.Domain.ValueObjects;

namespace Musify.Application.Services
{
    /// <summary>An upload intent sent by the client and the purpose it must have been issued for.</summary>
    public record ExpectedUpload(Guid IntentId, UploadIntentPurpose Purpose);
}
