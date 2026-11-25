using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminUserResponse(
        string Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        UserRole Role,
        DateTime CreatedAt,
        DateTime UpdatedAt);
}
