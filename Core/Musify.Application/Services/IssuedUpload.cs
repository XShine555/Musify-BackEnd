namespace Musify.Application.Services
{
    public record IssuedUpload(
        Guid IntentId,
        string Bucket,
        string Key,
        string ObjectName,
        string ContentType,
        string UploadUrl,
        int ExpiresInSeconds);
}
