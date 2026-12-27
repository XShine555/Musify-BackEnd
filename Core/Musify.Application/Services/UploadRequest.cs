using Musify.Domain.ValueObjects;

namespace Musify.Application.Services
{
    /// <param name="FileType">The file extension, with or without the leading dot.</param>
    /// <param name="ExpectedSizeBytes">Null when the client does not know it: the default of the purpose counts.</param>
    public record UploadRequest(
        UploadIntentPurpose Purpose,
        string FileType,
        string ContentType,
        long? ExpectedSizeBytes);
}
